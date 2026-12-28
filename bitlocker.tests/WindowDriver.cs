using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Runtime.ExceptionServices;
using System.Security;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Drive = BitLocker.Lib.DriveDetails;

namespace Bitlocker.Tests
{
	/// <summary>
	/// Remembers the choice without changing what this PC runs.
	/// </summary>
	internal class FakeAutostart : BitLocker.Lib.IAutostart
	{
		public string Error;

		public bool IsOn { get; set; }
		public bool IsMinimised { get; set; }
		public bool AsksForRights { get; set; }

		public void Set(bool on, bool minimised)
		{
			if (Error != null)
				throw new BitLocker.Lib.BitlockerException(Error);
			IsOn = on;
			IsMinimised = minimised;
		}
	}

	/// <summary>
	/// Opens the real main window off screen, and stands in for the user.
	/// </summary>
	internal class WindowDriver
	{
		public readonly MainWindow Window;
		public readonly FakeAutostart Autostart;

		/// <summary>Messages the user was asked, and the drives they were asked to confirm.</summary>
		public readonly List<string> Asked = new List<string>();

		public MessageBoxResult Answer = MessageBoxResult.Cancel;
		public bool Confirm;
		public string NewPassword;

		/// <summary>Passwords or recovery keys to give, in order, when asked to show who owns a drive.</summary>
		public readonly Queue<string> Proofs = new Queue<string>();

		/// <summary>The error shown each time a new password was asked for.</summary>
		public readonly List<string> PasswordErrors = new List<string>();

		private static SecureString Secure(string text) => new NetworkCredential("", text).SecurePassword;

		public int LanguageChanges;

		/// <summary>What to do with the settings. Returns whether to press OK.</summary>
		public Func<SettingsWindow, bool> Settings;

		public WindowDriver(MainWindow window = null, FakeAutostart autostart = null)
		{
			Autostart = autostart ?? new FakeAutostart();
			Window = window ?? new MainWindow(new BitLocker.Lib.DriveService(), Autostart);
			Window._languageChanged = () => LanguageChanges++;
			Window.WindowStartupLocation = WindowStartupLocation.Manual;
			Window.Left = -5000;
			Window.ShowInTaskbar = false;
			Window.ShowActivated = false;
			Window._ask = (text, buttons) =>
			{
				Asked.Add(text);
				return Answer;
			};
			Window._confirmDisableAutoUnlock = drives =>
			{
				Asked.Add("confirm " + Names(drives));
				return Confirm;
			};
			Window._askNewPassword = (drive, previous, error) =>
			{
				PasswordErrors.Add(error);
				string proof = Proofs.Count > 0 ? Proofs.Dequeue() : null;
				// Give up rather than try the same thing forever.
				return NewPassword == null || (previous != null && proof == null) ? null : new NewPassword { Password = Secure(NewPassword), Proof = Secure(proof) };
			};
			Window._askOwner = drive =>
			{
				Asked.Add("owner " + drive.Name);
				return Proofs.Count > 0 ? Secure(Proofs.Dequeue()) : null;
			};
			Window._showSettings = settings =>
			{
				bool result = Settings(settings);
				settings.Close();
				return result;
			};
			Window.Show();
			WaitUntil(() => Window.buttonRefresh.IsEnabled);
		}

		public string Password
		{
			get => Window.textPassword.Password;
			set => Window.textPassword.Password = value;
		}

		public string Message => Window.textMessage.Text;

		public string Listed => Names(Window.listDrives.Items.Cast<Drive>());

		public string Selected => Names(Window.listDrives.SelectedItems.Cast<Drive>().OrderBy(d => d.Name));

		public void Select(params string[] names)
		{
			Window.listDrives.UnselectAll();
			foreach (Drive drive in Window.listDrives.Items.Cast<Drive>().Where(d => names.Contains(d.Name)).ToList())
				Window.listDrives.SelectedItems.Add(drive);
		}

		public void Click(ButtonBase button)
		{
			if (!button.IsEnabled)
				throw new InvalidOperationException($"{button.Name} is disabled");
			button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
			WaitUntil(() => Window.buttonRefresh.IsEnabled);
		}

		public void Click(MenuItem item)
		{
			if (!item.IsEnabled)
				throw new InvalidOperationException($"{item.Name} is disabled");
			item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, item));
			WaitUntil(() => Window.buttonRefresh.IsEnabled);
		}

		public void Unlock(string password)
		{
			Password = password;
			Click(Window.buttonUnlock);
		}

		/// <summary>Raises the event directly, because a window that isn't active never gets keyboard focus.</summary>
		public void FocusPassword()
		{
			PasswordBox box = Window.textPassword;
			box.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, null, box)
			{
				RoutedEvent = Keyboard.GotKeyboardFocusEvent,
			});
		}

		public void Type(string text)
		{
			foreach (char c in text)
			{
				TextCompositionManager.StartComposition(
					new TextComposition(InputManager.Current, Window.textPassword, c.ToString()));
				Pump();
			}
		}

		public void ClickHeader(string title)
		{
			GridViewColumnHeader header = Descendants(Window.listDrives).OfType<GridViewColumnHeader>()
				.Single(h => (h.Column?.Header as DriveColumn)?.Title == title);
			header.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, header));
		}

		public DriveColumn Column(string title) => Window.Columns.Single(c => c.Title == title);

		public List<MenuItem> FilterMenu(string title) => Window.CreateFilterMenu(Column(title)).Items.OfType<MenuItem>().ToList();

		public void ToggleFilter(string title, string value)
		{
			MenuItem item = FilterMenu(title).Single(i => (string)i.Header == value);
			if (item.IsCheckable)
				item.IsChecked = !item.IsChecked;
			item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, item));
		}

		public static string Names(IEnumerable<Drive> drives) => string.Join(" ", drives.Select(d => d.Name));

		public static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
		{
			for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
			{
				DependencyObject child = VisualTreeHelper.GetChild(parent, i);
				yield return child;
				foreach (DependencyObject descendant in Descendants(child))
					yield return descendant;
			}
		}

		/// <summary>Lets WPF catch up with everything it has queued.</summary>
		public static void Pump()
		{
			Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
		}

		public static void WaitUntil(Func<bool> condition)
		{
			DateTime end = DateTime.UtcNow.AddSeconds(10);
			while (!condition())
			{
				if (DateTime.UtcNow > end)
					throw new TimeoutException("The window didn't respond in time.");
				Pump();
				Thread.Sleep(5);
			}
			Pump();
		}

		/// <summary>Runs a test on a thread set up for WPF.</summary>
		public static void Run(Action test)
		{
			Exception error = null;
			var thread = new Thread(() =>
			{
				SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
				try
				{
					test();
				}
				catch (Exception ex)
				{
					error = ex;
				}
				Dispatcher.CurrentDispatcher.InvokeShutdown();
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			thread.Join();
			if (error != null)
				ExceptionDispatchInfo.Capture(error).Throw();
		}

		public static void Run(Action<WindowDriver> test)
		{
			Run(() =>
			{
				var driver = new WindowDriver();
				try
				{
					test(driver);
				}
				finally
				{
					driver.Window.Close();
				}
			});
		}
	}
}
