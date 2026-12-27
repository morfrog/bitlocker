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
using Drive = BitLocker.Lib.Bitlocker.Drive;

namespace Bitlocker.Tests
{
	/// <summary>
	/// Opens the real main window off screen, and stands in for the user.
	/// </summary>
	internal class WindowDriver
	{
		public readonly MainWindow Window = new MainWindow
		{
			WindowStartupLocation = WindowStartupLocation.Manual,
			Left = -5000,
			ShowInTaskbar = false,
			ShowActivated = false,
		};

		/// <summary>Messages the user was asked, and the drives they were asked to confirm.</summary>
		public readonly List<string> Asked = new List<string>();

		public MessageBoxResult Answer = MessageBoxResult.Cancel;
		public bool Confirm;
		public string NewPassword;

		public WindowDriver()
		{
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
			Window._askNewPassword = name => NewPassword == null ? null : new NetworkCredential("", NewPassword).SecurePassword;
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
