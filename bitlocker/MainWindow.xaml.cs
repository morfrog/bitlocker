using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Net;
using System.Security;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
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
		internal readonly DispatcherTimer _idleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };

		// The dialogs. Replaced in tests, which can't answer them.
		internal Func<string, MessageBoxButton, MessageBoxResult> _ask;
		internal Func<string, SecureString> _askNewPassword;
		internal Func<List<Drive>, bool> _confirmDisableAutoUnlock;

		public MainWindow()
		{
			InitializeComponent();
			Columns.First().Sort = ListSortDirection.Ascending;
			_idleTimer.Tick += IdleTimer_Tick;
			_ask = (text, buttons) => MessageBox.Show(this, text, Title, buttons, MessageBoxImage.Warning,
				MessageBoxResult.Cancel);
			_confirmDisableAutoUnlock = drives => new DisableAutoUnlockWindow(drives) { Owner = this }.ShowDialog() == true;
			_askNewPassword = driveName =>
			{
				var dialog = new SetPasswordWindow(driveName) { Owner = this };
				return dialog.ShowDialog() == true ? dialog.Password : null;
			};
			if (!BitLocker.Lib.Bitlocker.EditionCanAddPasswords)
				buttonSetPassword.ToolTip = "Windows Home can't add passwords to drives. Windows Pro can.";
			UpdateControls();
		}

		internal IEnumerable<DriveColumn> Columns => gridView.Columns.Select(c => (DriveColumn)c.Header);

		private List<Drive> SelectedDrives => listDrives.SelectedItems.Cast<Drive>().ToList();

		// For actions that only make sense for one drive at a time.
		private Drive SelectedDrive => listDrives.SelectedItems.Count == 1 ? (Drive)listDrives.SelectedItem : null;

		private async void Window_Loaded(object sender, RoutedEventArgs e)
		{
			await RunAsync("Reading drives...");
		}

		private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
		{
			if (e.Key == Key.L && Keyboard.Modifiers == ModifierKeys.Control)
			{
				SelectLockedDrives();
				e.Handled = true;
			}
		}

		internal void SelectLockedDrives()
		{
			if (_busy || !listDrives.Items.Cast<Drive>().Any(d => d.Locked))
				return;

			// Locked drives that are already selected stay selected, which keeps any password typed for them.
			foreach (Drive drive in listDrives.Items)
			{
				if (!drive.Locked)
					listDrives.SelectedItems.Remove(drive);
				else if (!listDrives.SelectedItems.Contains(drive))
					listDrives.SelectedItems.Add(drive);
			}
		}

		private async void ButtonRefresh_Click(object sender, RoutedEventArgs e)
		{
			await RunAsync("Reading drives...");
		}

		private async void ButtonUnlock_Click(object sender, RoutedEventArgs e)
		{
			List<Drive> drives = SelectedDrives.Where(d => d.Locked).ToList();
			bool useRemembered = _standInShown;
			bool typing = textPassword.IsKeyboardFocused;
			SecureString password = useRemembered ? _remembered : textPassword.SecurePassword;

			if (await RunOnEachAsync("Unlocking", drives, d => d.Unlock(ToPlainText(password)), "unlocked"))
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
			await RunOnEachAsync("Locking", SelectedDrives.Where(d => d.CanLock).ToList(), d => d.Lock(), "locked");
		}

		private async void ButtonSetPassword_Click(object sender, RoutedEventArgs e)
		{
			await SetPasswordAsync(SelectedDrive);
		}

		/// <summary>
		/// Asks for a new password and gives it to the drive. Returns whether that and the reload succeeded.
		/// </summary>
		private async Task<bool> SetPasswordAsync(Drive drive)
		{
			SecureString password = _askNewPassword(drive.Name);
			return password != null && await RunAsync($"Setting a password for {drive.Name}...",
				() => drive.SetPassword(ToPlainText(password)), $"{drive.Name} now has a password.");
		}

		private async void ButtonDisableAutoUnlock_Click(object sender, RoutedEventArgs e)
		{
			// Passwords are set one drive at a time, so only offer that when there is one.
			Drive drive = SelectedDrive;
			if (drive?.CanSetPassword == true)
			{
				MessageBoxResult answer = _ask($"{drive.Name} has no password. Without auto-unlock, " +
					(drive.HasRecoveryKey ? "you would need to type its 48-digit recovery key every time." : "there would be no way to open it.") +
					"\n\nSet a password first?", drive.HasRecoveryKey ? MessageBoxButton.YesNoCancel : MessageBoxButton.OKCancel);
				if (answer == MessageBoxResult.Cancel)
					return;
				if (answer != MessageBoxResult.No && !await SetPasswordAsync(drive))
					return;
			}

			// Drives with no other way in are left out of the warning: DisableAutoUnlock refuses them and explains why.
			List<Drive> drives = SelectedDrives.Where(d => d.AutoUnlock).ToList();
			List<Drive> possible = drives.Where(d => d.HasPassword || d.HasRecoveryKey).ToList();
			if (possible.Count > 0 && !_confirmDisableAutoUnlock(possible))
				return;

			await RunOnEachAsync("Turning off auto-unlock for", drives, d => d.DisableAutoUnlock(),
				"set to stay locked after a restart, but open for now");
		}

		private void ListDrives_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			if (!_busy)
			{
				// A password typed for one locked drive should not be sent to another. One typed while an
				// unlocked drive is selected is meant for whichever drive is picked next, so keep it.
				// Adding or removing drives while keeping at least one of the same locked drives is fine.
				if (e.RemovedItems.OfType<Drive>().Any(d => d.Locked)
					&& !SelectedDrives.Except(e.AddedItems.OfType<Drive>()).Any(d => d.Locked))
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

		internal static string MakeFake(int length)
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

		/// <summary>
		/// Runs an action on each drive, carrying on if some fail, and reports the results. Returns whether any succeeded.
		/// </summary>
		private async Task<bool> RunOnEachAsync(string verb, List<Drive> drives, Action<Drive> action, string done)
		{
			var succeeded = new List<string>();
			var failed = new List<KeyValuePair<string, string>>(); // Error message, drive name
			string Errors() => drives.Count == 1
				? failed[0].Key
				: string.Join("\n", failed.GroupBy(f => f.Key, f => f.Value).Select(g => $"{g.Key} ({string.Join(", ", g)})"));

			bool reloaded = await RunAsync($"{verb} {string.Join(", ", drives.Select(d => d.Name))}...", () =>
			{
				foreach (Drive drive in drives)
				{
					try
					{
						action(drive);
						succeeded.Add(drive.Name);
					}
					catch (BitlockerException ex)
					{
						failed.Add(new KeyValuePair<string, string>(ex.Message, drive.Name));
					}
				}
				// Nothing changed, so there is no need to reload the drives.
				if (succeeded.Count == 0)
					throw new BitlockerException(Errors());
			});
			if (succeeded.Count == 0)
				return false;

			var lines = new List<string> { $"{string.Join(", ", succeeded)} {(succeeded.Count == 1 ? "is" : "are")} {done}." };
			if (failed.Count > 0)
				lines.Add(Errors());
			if (!reloaded)
				lines.Add(textMessage.Text);
			textMessage.Text = string.Join("\n", lines);
			return true;
		}

		private void ColumnHeader_Click(object sender, RoutedEventArgs e)
		{
			// The empty space after the last column is also a header, but has no column.
			if (!((e.OriginalSource as GridViewColumnHeader)?.Column?.Header is DriveColumn clicked))
				return;

			ListSortDirection direction = clicked.Sort == ListSortDirection.Ascending
				? ListSortDirection.Descending
				: ListSortDirection.Ascending;
			foreach (DriveColumn column in Columns)
				column.Sort = column == clicked ? direction : (ListSortDirection?)null;
			ApplySortAndFilter();
		}

		private void ButtonFilter_Click(object sender, RoutedEventArgs e)
		{
			e.Handled = true; // Don't sort as well.
			var button = (Button)sender;
			ContextMenu menu = CreateFilterMenu((DriveColumn)button.DataContext);
			menu.PlacementTarget = button;
			menu.Placement = PlacementMode.Bottom;
			menu.IsOpen = true;
		}

		internal ContextMenu CreateFilterMenu(DriveColumn column)
		{
			var menu = new ContextMenu();
			var drives = (List<Drive>)listDrives.ItemsSource ?? new List<Drive>();
			// Include ticked values that no drive has any more, so they can be unticked.
			foreach (string value in drives.OrderBy(column.GetSortValue).Select(column.GetText).Union(column.Allowed))
			{
				var item = new MenuItem
				{
					Header = value == "" ? "(Blank)" : value,
					IsCheckable = true,
					IsChecked = column.Allowed.Contains(value),
					StaysOpenOnClick = true,
				};
				item.Click += (sender, e) =>
				{
					if (item.IsChecked)
						column.Allowed.Add(value);
					else
						column.Allowed.Remove(value);
					column.FilterChanged();
					ApplySortAndFilter();
				};
				menu.Items.Add(item);
			}

			var clear = new MenuItem { Header = "_Clear filter" };
			clear.Click += (sender, e) =>
			{
				column.Allowed.Clear();
				column.FilterChanged();
				ApplySortAndFilter();
			};
			menu.Items.Add(new Separator());
			menu.Items.Add(clear);
			return menu;
		}

		/// <summary>
		/// Updates which drives are listed and in what order. Drives that get hidden are also deselected.
		/// </summary>
		private void ApplySortAndFilter()
		{
			if (listDrives.ItemsSource == null)
				return;

			ICollectionView view = CollectionViewSource.GetDefaultView(listDrives.ItemsSource);
			using (view.DeferRefresh())
			{
				DriveColumn sorted = Columns.First(c => c.Sort != null);
				view.SortDescriptions.Clear();
				view.SortDescriptions.Add(new SortDescription(sorted.SortProperty, sorted.Sort.Value));
				view.SortDescriptions.Add(new SortDescription(nameof(Drive.Name), ListSortDirection.Ascending));
				view.Filter = d => Columns.All(c => c.Accepts((Drive)d));
			}
		}

		private void ShowDrives(List<Drive> drives)
		{
			List<Drive> previous = SelectedDrives;
			listDrives.ItemsSource = drives;
			ApplySortAndFilter();
			List<Drive> visible = listDrives.Items.Cast<Drive>().ToList();
			foreach (Drive drive in visible.Where(d => previous.Any(p => p.DeviceID == d.DeviceID)))
				listDrives.SelectedItems.Add(drive);

			if (listDrives.SelectedItems.Count == 0)
			{
				listDrives.SelectedItem = visible.FirstOrDefault(d => d.Locked);
				if (previous.Any(d => d.Locked))
					ResetPassword();
			}
		}

		private void UpdateControls()
		{
			List<Drive> selected = SelectedDrives;
			listDrives.IsEnabled = !_busy;
			textPassword.IsEnabled = !_busy;
			textRevealed.IsEnabled = !_busy;
			buttonReveal.IsEnabled = !_busy;
			buttonUnlock.IsEnabled = !_busy && selected.Any(d => d.Locked) && textPassword.SecurePassword.Length > 0;
			buttonLock.IsEnabled = !_busy && selected.Any(d => d.CanLock);
			buttonSetPassword.IsEnabled = !_busy && SelectedDrive?.CanSetPassword == true;
			buttonDisableAutoUnlock.IsEnabled = !_busy && selected.Any(d => d.AutoUnlock);
			buttonRefresh.IsEnabled = !_busy;
		}
	}
}
