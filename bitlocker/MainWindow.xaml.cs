using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using BitLocker.Lib;
using Drive = BitLocker.Lib.Bitlocker.Drive;

namespace Bitlocker
{
	/// <summary>
	/// Interaction logic for MainWindow.xaml
	/// </summary>
	public partial class MainWindow : Window
	{
		// The last password that worked. SecureString keeps it encrypted in memory with a key held by Windows.
		private SecureString _remembered;

		// Whether the password box holds a fake of the same length instead of the remembered password.
		// The fake is never sent to a drive.
		private bool _standInShown;
		private bool _busy;

		// Swaps a password that has already worked back to the fake when the user stops typing.
		private readonly DispatcherTimer _idleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };

		public MainWindow()
		{
			InitializeComponent();
			_idleTimer.Tick += IdleTimer_Tick;
			UpdateControls();
		}

		private Drive SelectedDrive => listDrives.SelectedItem as Drive;

		private async void Window_Loaded(object sender, RoutedEventArgs e)
		{
			await RunAsync("Reading drives...");
		}

		private async void ButtonRefresh_Click(object sender, RoutedEventArgs e)
		{
			await RunAsync("Reading drives...");
		}

		private async void ButtonUnlock_Click(object sender, RoutedEventArgs e)
		{
			Drive drive = SelectedDrive;
			bool useRemembered = _standInShown;
			bool typing = textPassword.IsKeyboardFocused;
			SecureString password = useRemembered ? _remembered : textPassword.SecurePassword;

			bool unlocked = false;
			await RunAsync($"Unlocking {drive.Name}...", () =>
			{
				drive.Unlock(ToPlainText(password));
				unlocked = true;
			}, $"{drive.Name} is unlocked.");

			if (unlocked)
			{
				_remembered = password;
				ResetPassword();
				// Focusing the password box brings the real password back, so move focus off it.
				listDrives.Focus();
				return;
			}

			// Focusing the box would needlessly bring back the real password.
			if (useRemembered && !typing)
				return;

			if (buttonReveal.IsChecked == true)
			{
				textRevealed.SelectAll();
				textRevealed.Focus();
			}
			else
			{
				textPassword.SelectAll();
				textPassword.Focus();
			}
		}

		private async void ButtonLock_Click(object sender, RoutedEventArgs e)
		{
			Drive drive = SelectedDrive;
			await RunAsync($"Locking {drive.Name}...", drive.Lock, $"{drive.Name} is locked.");
		}

		private void ListDrives_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			if (!_busy)
			{
				// A password typed for one locked drive should not be sent to another. One typed while an
				// unlocked drive is selected is meant for whichever drive is picked next, so keep it.
				if (e.RemovedItems.OfType<Drive>().Any(d => d.Locked))
					ResetPassword();
				textMessage.Text = "";
			}
			UpdateControls();
		}

		private void TextPassword_PasswordChanged(object sender, RoutedEventArgs e)
		{
			_standInShown = false;
			RestartIdleTimer();
			// Only keep a readable copy while the password is being shown.
			if (buttonReveal.IsChecked == true && textRevealed.Text != textPassword.Password)
				textRevealed.Text = textPassword.Password;
			UpdateControls();
		}

		private void TextRevealed_TextChanged(object sender, TextChangedEventArgs e)
		{
			if (buttonReveal.IsChecked == true && textPassword.Password != textRevealed.Text)
				textPassword.Password = textRevealed.Text;
		}

		private void ButtonReveal_Changed(object sender, RoutedEventArgs e)
		{
			bool reveal = buttonReveal.IsChecked == true;
			if (reveal)
				RestorePassword();
			textRevealed.Text = reveal ? textPassword.Password : "";
			textRevealed.Visibility = reveal ? Visibility.Visible : Visibility.Collapsed;
			textPassword.Visibility = reveal ? Visibility.Collapsed : Visibility.Visible;
			labelPassword.Target = reveal ? (UIElement)textRevealed : textPassword;
			RestartIdleTimer();
		}

		private void TextPassword_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
		{
			RestorePassword();
		}

		private void TextPassword_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
		{
			// The box may already have focus if the fake was swapped in while the user was idle.
			RestorePassword();
		}

		private void TextPassword_PreviewTextInput(object sender, TextCompositionEventArgs e)
		{
			// Keys such as Escape also arrive here, as control characters.
			if (!string.IsNullOrEmpty(e.Text) && !char.IsControl(e.Text[0]))
				RestorePassword();
		}

		private void TextPassword_PreviewExecuted(object sender, ExecutedRoutedEventArgs e)
		{
			// Edits that don't arrive as text input.
			switch ((e.Command as RoutedCommand)?.Name)
			{
				case "Space":
				case "Backspace":
				case "Delete":
				case "DeletePreviousWord":
				case "DeleteNextWord":
				case "Paste":
					RestorePassword();
					break;
			}
		}

		private void RestartIdleTimer()
		{
			_idleTimer.Stop();
			_idleTimer.Start();
		}

		private void IdleTimer_Tick(object sender, EventArgs e)
		{
			if (_busy)
				return; // Try again after another interval.

			_idleTimer.Stop();
			// Leave a password alone until it has unlocked a drive.
			if (_standInShown || _remembered == null || textPassword.Password != ToPlainText(_remembered))
				return;

			int start, length;
			if (textRevealed.IsKeyboardFocused)
			{
				start = textRevealed.SelectionStart;
				length = textRevealed.SelectionLength;
				buttonReveal.IsChecked = false;
				textPassword.Focus();
			}
			else
			{
				PasswordBoxSelection.Get(textPassword, out start, out length);
			}
			ResetPassword();
			PasswordBoxSelection.Set(textPassword, start, length);
		}

		/// <summary>
		/// Swaps the fake for the real password, if it is showing, without moving the caret.
		/// </summary>
		private void RestorePassword()
		{
			if (!_standInShown)
				return;

			PasswordBoxSelection.Get(textPassword, out int start, out int length);
			textPassword.Password = ToPlainText(_remembered);
			PasswordBoxSelection.Set(textPassword, start, length);
		}

		/// <summary>
		/// Removes any real password from the box, leaving the stand-in if there is a remembered one to use.
		/// </summary>
		private void ResetPassword()
		{
			buttonReveal.IsChecked = false;
			textPassword.Password = _remembered != null ? MakeFake(_remembered.Length) : "";
			PasswordBoxSelection.Set(textPassword, _remembered?.Length ?? 0, 0);
			_standInShown = _remembered != null;
			UpdateControls();
		}

		private static string MakeFake(int length)
		{
			const string text = "password1234";
			return string.Concat(Enumerable.Repeat(text, length / text.Length + 1)).Substring(0, length);
		}

		private static string ToPlainText(SecureString password)
		{
			return new NetworkCredential("", password).Password;
		}

		/// <summary>
		/// Runs an optional action and then reloads the drives, off the UI thread. Returns whether it all succeeded.
		/// </summary>
		private async Task<bool> RunAsync(string progress, Action action = null, string success = "")
		{
			_busy = true;
			textMessage.Text = progress;
			UpdateControls();
			try
			{
				if (action != null)
					await Task.Run(action);
				ShowDrives(await Task.Run(() => BitLocker.Lib.Bitlocker.GetDrives()));
				textMessage.Text = success;
				return true;
			}
			catch (BitlockerException ex)
			{
				textMessage.Text = ex.Message;
				return false;
			}
			finally
			{
				_busy = false;
				UpdateControls();
			}
		}

		private void ShowDrives(List<Drive> drives)
		{
			Drive previous = SelectedDrive;
			string selected = previous?.DeviceID;
			listDrives.ItemsSource = drives;
			listDrives.SelectedItem = drives.FirstOrDefault(d => d.DeviceID == selected)
				?? drives.FirstOrDefault(d => d.Locked);
			if (previous?.Locked == true && SelectedDrive?.DeviceID != selected)
				ResetPassword();
		}

		private void UpdateControls()
		{
			bool locked = !_busy && SelectedDrive?.Locked == true;
			listDrives.IsEnabled = !_busy;
			textPassword.IsEnabled = !_busy;
			textRevealed.IsEnabled = !_busy;
			buttonReveal.IsEnabled = !_busy;
			buttonUnlock.IsEnabled = locked && textPassword.SecurePassword.Length > 0;
			buttonLock.IsEnabled = !_busy && SelectedDrive?.CanLock == true;
			buttonRefresh.IsEnabled = !_busy;
		}
	}
}
