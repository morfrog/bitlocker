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
using Drive = BitLocker.Lib.DriveDetails;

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
		private HelpWindow _help;

		// Swaps a password that has already worked back to the fake when the user stops typing.
		internal readonly DispatcherTimer _idleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };

		// The dialogs. Replaced in tests, which can't answer them.
		internal Func<string, MessageBoxButton, MessageBoxResult> _ask;
		internal Func<Drive, NewPassword, string, NewPassword> _askNewPassword;
		internal Func<Drive, SecureString> _askOwner;
		internal Func<List<Drive>, bool> _confirmDisableAutoUnlock;
		internal Func<SettingsWindow, bool> _showSettings;
		internal Action<AboutWindow> _showAbout = window => window.ShowDialog();

		/// <summary>Opens this window again in the new language.</summary>
		internal Action _languageChanged;

		private readonly IDriveService _drives;

		private readonly IAutostart _autostart;
		private readonly Action _atStartup;

		// The service locks drives at startup by itself. Without it, this app has to be running.
		private bool AppLocksDrives => !_drives.NeedsProof;

		/// <param name="atStartup">What to do before reading the drives, if Windows ran the app at startup.</param>
		public MainWindow(IDriveService driveService, IAutostart autostart, Action atStartup = null)
		{
			_drives = driveService;
			_autostart = autostart;
			_atStartup = atStartup;
			InitializeComponent();
			Columns.First().Sort = ListSortDirection.Ascending;
			_idleTimer.Tick += IdleTimer_Tick;
			_ask = (text, buttons) => MessageBox.Show(this, text, Title, buttons, MessageBoxImage.Warning,
				MessageBoxResult.Cancel);
			_confirmDisableAutoUnlock = drives => new DisableAutoUnlockWindow(drives, AppLocksDrives ? _autostart : null) { Owner = this }.ShowDialog() == true;
			_showSettings = window => window.ShowDialog() == true;
			_askNewPassword = (drive, previous, error) =>
			{
				var dialog = new SetPasswordWindow(drive, _drives.NeedsProof) { Owner = this };
				if (previous != null)
					dialog.ShowError(previous, error);
				return dialog.ShowDialog() == true ? dialog.Entered : null;
			};
			_askOwner = drive =>
			{
				var dialog = new ConfirmOwnerWindow(drive) { Owner = this };
				return dialog.ShowDialog() == true ? dialog.Proof : null;
			};
			UpdateControls();
		}

		/// <summary>Makes a new window like this one, to show it in a new language.</summary>
		internal MainWindow Reopen()
		{
			Rect place = RestoreBounds;
			return new MainWindow(_drives, _autostart)
			{
				WindowStartupLocation = WindowStartupLocation.Manual,
				Left = place.Left,
				Top = place.Top,
				Width = place.Width,
				Height = place.Height,
				WindowState = WindowState,
			};
		}

		internal IEnumerable<DriveColumn> Columns => gridView.Columns.Select(c => (DriveColumn)c.Header);

		// Including any hidden by a filter.
		private List<Drive> AllDrives => (List<Drive>)listDrives.ItemsSource ?? new List<Drive>();

		private List<Drive> SelectedDrives => listDrives.SelectedItems.Cast<Drive>().ToList();

		// For actions that only make sense for one drive at a time.
		private Drive SelectedDrive => listDrives.SelectedItems.Count == 1 ? (Drive)listDrives.SelectedItem : null;

		private async void Window_Loaded(object sender, RoutedEventArgs e)
		{
			if (!await RunAsync(_atStartup == null ? Strings.Get("ReadingDrives") : Strings.Get("LockingDrives"), _atStartup))
				return;

			List<string> open = AllDrives.Where(d => d.StartupLockFailed).Select(d => d.Name).ToList();
			if (open.Count > 0)
			{
				ShowMessage(Strings.ForDrives("StartupLockFailed", open), isError: true);
				WindowState = WindowState.Normal; // So that it's noticed.
			}
			else if (AppLocksDrives && AllDrives.Any(d => d.LocksAtStartup) && !IsAutostartOn())
			{
				ShowMessage(Strings.Get("WontLock", Strings.List(AllDrives.Where(d => d.LocksAtStartup).Select(d => d.Name))), isError: true);
			}
		}

		private bool IsAutostartOn()
		{
			try
			{
				return _autostart.IsOn;
			}
			catch (BitlockerException)
			{
				return false; // Opening Settings shows why.
			}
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
			await RunAsync(Strings.Get("ReadingDrives"));
		}

		private async void ButtonUnlock_Click(object sender, RoutedEventArgs e)
		{
			List<Drive> drives = SelectedDrives.Where(d => d.Locked).ToList();
			bool useRemembered = _standInShown;
			bool typing = textPassword.IsKeyboardFocused;
			SecureString password = useRemembered ? _remembered : textPassword.SecurePassword;

			if (await RunOnEachAsync("UnlockingNames", drives, d => _drives.Unlock(d.DeviceID, ToPlainText(password)), () => "Unlocked"))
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
			await RunOnEachAsync("LockingNames", SelectedDrives.Where(d => d.CanLock).ToList(), d => _drives.Lock(d.DeviceID), () => "NowLocked");
		}

		private async void MenuSetPassword_Click(object sender, RoutedEventArgs e)
		{
			await SetPasswordAsync(SelectedDrive);
		}

		/// <summary>
		/// Asks for a new password and gives it to the drive. Returns whether that and the reload succeeded.
		/// </summary>
		private async Task<bool> SetPasswordAsync(Drive drive)
		{
			NewPassword entered = null;
			do
			{
				entered = _askNewPassword(drive, entered, textMessage.Text);
				if (entered == null)
					return false;
				NewPassword current = entered;
				if (drive.HasAppPassword && BitLocker.Lib.Bitlocker.IsRecoveryKey(ToPlainText(current.Password)))
					return await RemoveAppPasswordAsync(drive, current.Password);
				if (await RunAsync(Strings.Get("SettingPassword", drive.Name),
					() => _drives.SetPassword(drive.DeviceID, ToPlainText(current.Password), ToPlainText(current.Proof)),
					BitLocker.Lib.Bitlocker.EditionCanAddPasswords
						? Strings.Get("PasswordSet", drive.Name)
						: Strings.Get("AppPasswordSet", drive.Name)))
					return true;
			}
			while (_drives.NeedsProof); // The proof may only have been mistyped, so let the user correct it.
			return false;
		}

		/// <summary>
		/// Offers to go back to the recovery key, for when the user enters it as the new password.
		/// </summary>
		private async Task<bool> RemoveAppPasswordAsync(Drive drive, SecureString recoveryKey)
		{
			if (_ask(Strings.Get("AskRemovePassword", drive.Name), MessageBoxButton.YesNo) != MessageBoxResult.Yes)
				return false;
			return await RunAsync(Strings.Get("RemovingPassword", drive.Name),
				() => _drives.RemoveAppPassword(drive.DeviceID, ToPlainText(recoveryKey)),
				Strings.Get("PasswordRemoved", drive.Name));
		}

		/// <summary>
		/// Asks for each drive's password or recovery key, if that's needed. Returns null if the user cancels.
		/// </summary>
		private Dictionary<string, string> AskOwners(IEnumerable<Drive> drives)
		{
			var proofs = new Dictionary<string, string>();
			foreach (Drive drive in drives.Where(d => _drives.NeedsProof))
			{
				SecureString proof = _askOwner(drive);
				if (proof == null)
					return null;
				proofs[drive.DeviceID] = ToPlainText(proof);
			}
			return proofs;
		}

		private void ButtonMenu_Click(object sender, RoutedEventArgs e)
		{
			var button = (Button)sender;
			button.ContextMenu.PlacementTarget = button;
			button.ContextMenu.IsOpen = true;
		}

		// A click on the arrow while its menu is open closes the menu. Without this, the same click would open it again.
		private void Menu_Opened(object sender, RoutedEventArgs e) => ((ContextMenu)sender).PlacementTarget.IsHitTestVisible = false;

		private void Menu_Closed(object sender, RoutedEventArgs e)
		{
			UIElement button = ((ContextMenu)sender).PlacementTarget;
			Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => button.IsHitTestVisible = true));
		}

		private void MenuAbout_Click(object sender, RoutedEventArgs e) => _showAbout(new AboutWindow { Owner = this });

		private async void MenuDisableAutoUnlock_Click(object sender, RoutedEventArgs e)
		{
			if (!SelectedDrives.Any(d => d.CanDisableAutoUnlock))
			{
				List<Drive> locking = SelectedDrives.Where(d => d.LocksAtStartup).ToList();
				Dictionary<string, string> proofs = AskOwners(locking);
				if (proofs == null)
					return;
				await RunOnEachAsync("ChangingNames", locking,
					d => _drives.StopLockingAtStartup(d.DeviceID, proofs.TryGetValue(d.DeviceID, out string proof) ? proof : null),
					() => "StoppedLocking");
				return;
			}

			// Passwords are set one drive at a time, so only offer that when there is one.
			Drive drive = SelectedDrive;
			if (drive?.CanSetPassword == true && !drive.HasAppPassword)
			{
				MessageBoxResult answer = _ask(Strings.Get(drive.HasRecoveryKey ? "AskSetPassword_HasKey" : "AskSetPassword_NoKey", drive.Name), drive.HasRecoveryKey ? MessageBoxButton.YesNoCancel : MessageBoxButton.OKCancel);
				if (answer == MessageBoxResult.Cancel)
					return;
				if (answer != MessageBoxResult.No && !await SetPasswordAsync(drive))
					return;
			}

			// Drives with no other way in are left out of the warning: DisableAutoUnlock refuses them and explains why.
			List<Drive> drives = SelectedDrives.Where(d => d.CanDisableAutoUnlock).ToList();
			List<Drive> possible = drives.Where(d => d.HasPassword || d.HasRecoveryKey).ToList();
			if (possible.Count > 0 && !_confirmDisableAutoUnlock(possible))
				return;

			bool atStartup = false;
			await RunOnEachAsync("TurningOffNames", drives, d => atStartup |= DisableAutoUnlock(d),
				() => !atStartup ? "StaysLocked" : AppLocksDrives ? "AppLocks" : "ServiceLocks");
		}

		/// <summary>Returns whether the drive will be locked at startup instead.</summary>
		private bool DisableAutoUnlock(Drive drive)
		{
			if (!_drives.DisableAutoUnlock(drive.DeviceID))
				return false;
			if (AppLocksDrives)
			{
				try
				{
					_autostart.Set(on: true, minimised: true);
				}
				catch (BitlockerException)
				{
					// Don't say that the drive will be locked if nothing will lock it.
					_drives.StopLockingAtStartup(drive.DeviceID);
					throw;
				}
			}
			return true;
		}

		private async void ButtonSettings_Click(object sender, RoutedEventArgs e)
		{
			bool wasOn, wasMinimised;
			try
			{
				wasOn = _autostart.IsOn;
				wasMinimised = _autostart.IsMinimised;
			}
			catch (BitlockerException ex)
			{
				ShowMessage(ex.Message, isError: true);
				return;
			}
			var window = new SettingsWindow(wasOn, wasMinimised, UserLanguage.Saved);
			if (IsVisible)
				window.Owner = this;
			if (!_showSettings(window))
				return;

			bool on = window.RunAtStartup;
			bool minimised = window.RunMinimised;
			if (on != wasOn || minimised != wasMinimised)
			{
				// Opening the window again would hide the error.
				if (!await ChangeStartupAsync(on, minimised))
					return;
			}

			if (window.ChosenLanguage == UserLanguage.Saved)
				return;
			try
			{
				UserLanguage.Saved = window.ChosenLanguage;
				_languageChanged?.Invoke();
			}
			catch (BitlockerException ex)
			{
				ShowMessage(ex.Message, isError: true);
			}
		}

		/// <summary>Returns false if there was an error.</summary>
		private async Task<bool> ChangeStartupAsync(bool on, bool minimised)
		{
			List<Drive> locking = AllDrives.Where(d => AppLocksDrives && !on && d.LocksAtStartup).ToList();
			if (locking.Count > 0 && _ask(Strings.Get("AskStopRunning", Strings.List(locking.Select(d => d.Name))), MessageBoxButton.YesNo) != MessageBoxResult.Yes)
				return true;

			return await RunAsync(Strings.Get("SavingSettings"), () =>
			{
				_autostart.Set(on, minimised);
				foreach (Drive drive in locking)
					_drives.StopLockingAtStartup(drive.DeviceID);
			}, Strings.Get(!on ? "WontRun" : minimised ? "WillRunMinimised" : "WillRun"));
		}

		private void ButtonHelp_Click(object sender, RoutedEventArgs e)
		{
			// Not a dialog, so it can stay open while following the steps in it.
			if (_help == null)
			{
				_help = new HelpWindow { Owner = this };
				_help.Closed += (s, args) => _help = null;
				_help.Show();
			}
			_help.Activate();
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
				ShowMessage("");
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

		private void ShowMessage(string text, bool isError = false)
		{
			textMessage.Text = text;
			textMessage.Tag = isError ? "Error" : null;
		}

		/// <summary>
		/// Runs an optional action and then reloads the drives, off the UI thread. Returns whether it all succeeded.
		/// </summary>
		private async Task<bool> RunAsync(string progress, Action action = null, string success = "")
		{
			_busy = true;
			ShowMessage(progress);
			UpdateControls();
			try
			{
				if (action != null)
					await Task.Run(action);
				ShowDrives(await Task.Run(() => _drives.GetDrives()));
				ShowMessage(success);
				return true;
			}
			catch (BitlockerException ex)
			{
				ShowMessage(ex.Message, isError: true);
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
		/// <param name="progress">The name of the message to show meanwhile.</param>
		/// <param name="done">Gets the name of the message for drives it worked on.</param>
		private async Task<bool> RunOnEachAsync(string progress, List<Drive> drives, Action<Drive> action, Func<string> done)
		{
			var succeeded = new List<string>();
			var failed = new List<KeyValuePair<string, string>>(); // Error message, drive name
			string Errors() => drives.Count == 1
				? failed[0].Key
				: string.Join("\n", failed.GroupBy(f => f.Key, f => f.Value).Select(g => $"{g.Key} ({Strings.List(g)})"));

			bool reloaded = await RunAsync(Strings.Get(progress, Strings.List(drives.Select(d => d.Name))), () =>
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

			var lines = new List<string> { Strings.ForDrives(done(), succeeded) };
			if (failed.Count > 0)
				lines.Add(Errors());
			if (!reloaded)
				lines.Add(textMessage.Text);
			ShowMessage(string.Join("\n", lines), isError: failed.Count > 0 || !reloaded);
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
			List<Drive> drives = AllDrives;
			// Include ticked values that no drive has any more, so they can be unticked.
			foreach (string value in drives.OrderBy(column.GetSortValue).Select(column.GetText).Union(column.Allowed))
			{
				var item = new MenuItem
				{
					Header = value == "" ? Strings.Get("Blank") : value,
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

			var clear = new MenuItem { Header = Strings.Get("ClearFilter") };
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

		/// <summary>Explains why a password can't be set, or what kind it will be. Returns null if there's nothing to add.</summary>
		private static string DescribeSetPassword(List<Drive> selected)
		{
			if (selected.Count != 1)
				return selected.Count == 0 ? Strings.Get("SelectADrive") : Strings.Get("SelectOneDrive");
			Drive drive = selected[0];
			bool appOnly = !BitLocker.Lib.Bitlocker.EditionCanAddPasswords;
			if (drive.CanSetPassword)
				return appOnly ? Strings.Get("AppPasswordTip") : null;
			// Before the lock, because unlocking the drive wouldn't help.
			if (drive.HasPassword)
				return Strings.Get("HasWindowsPassword");
			if (drive.Locked)
				return Strings.Get("UnlockFirst");
			return !drive.CanLock ? Strings.Get("CantSetHere")
				: Strings.Get("NeedsRecoveryKey");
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
			buttonLockMenu.IsEnabled = !_busy;
			menuSetPassword.IsEnabled = !_busy && SelectedDrive?.CanSetPassword == true;
			menuSetPassword.ToolTip = DescribeSetPassword(selected);
			bool canDisable = selected.Any(d => d.CanDisableAutoUnlock);
			bool canStop = !canDisable && selected.Any(d => d.LocksAtStartup);
			menuDisableAutoUnlock.IsEnabled = !_busy && (canDisable || canStop);
			menuDisableAutoUnlock.Header = canStop ? Strings.Get("StopLocking") : Strings.Get("TurnOffMenu");
			buttonRefresh.IsEnabled = !_busy;
			buttonSettings.IsEnabled = !_busy;
		}
	}
}
