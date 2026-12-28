using System;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows;

namespace Bitlocker
{
	/// <summary>
	/// Keeps one window open for each signed-in user. Opening the app again brings that window forward instead.
	/// </summary>
	internal sealed class SingleInstance : IDisposable
	{
		private readonly EventWaitHandle _show;
		private RegisteredWaitHandle _wait;
		private Window _window;

		private SingleInstance(EventWaitHandle show)
		{
			_show = show;
		}

		/// <summary>Copies in different folders are separate, so one being developed can run beside the installed one.</summary>
		public static string GetName(string program)
		{
			using (var sha = SHA256.Create())
				return @"Local\BitLocker Manager " + BitConverter.ToString(sha.ComputeHash(Encoding.Unicode.GetBytes(program.ToUpperInvariant()))).Replace("-", "");
		}

		/// <summary>Returns whether the app is already open.</summary>
		/// <param name="show">Whether to bring it forward.</param>
		public static bool IsRunning(string name, bool show)
		{
			try
			{
				if (!EventWaitHandle.TryOpenExisting(name, EventWaitHandleRights.Modify | EventWaitHandleRights.Synchronize, out EventWaitHandle existing))
					return false;
				using (existing)
				{
					if (show)
					{
						AllowSetForegroundWindow(ASFW_ANY);
						existing.Set();
					}
				}
				return true;
			}
			catch (UnauthorizedAccessException)
			{
				return false; // Better a second window than none.
			}
		}

		/// <summary>Returns null if another copy opened first.</summary>
		public static SingleInstance Claim(string name)
		{
			// A standalone app runs as administrator, but the next copy starts without those rights and still has to reach it.
			var security = new EventWaitHandleSecurity();
			using (WindowsIdentity user = WindowsIdentity.GetCurrent())
				security.AddAccessRule(new EventWaitHandleAccessRule(user.User, EventWaitHandleRights.FullControl, AccessControlType.Allow));
			security.AddAccessRule(new EventWaitHandleAccessRule(new SecurityIdentifier(WellKnownSidType.InteractiveSid, null),
				EventWaitHandleRights.Modify | EventWaitHandleRights.Synchronize, AccessControlType.Allow));

			var show = new EventWaitHandle(false, EventResetMode.AutoReset, name, out bool created, security);
			if (created)
				return new SingleInstance(show);
			show.Dispose();
			return null;
		}

		/// <summary>Brings this window forward whenever another copy starts, instead of any earlier one.</summary>
		public void Watch(Window window)
		{
			_window = window;
			_wait?.Unregister(null);
			_wait = ThreadPool.RegisterWaitForSingleObject(_show, (state, timedOut) => window.Dispatcher.BeginInvoke(new Action(() =>
			{
				if (window.WindowState == WindowState.Minimized)
					SystemCommands.RestoreWindow(window);
				window.Activate();
			})), null, Timeout.Infinite, executeOnlyOnce: false);
			window.Closed += (s, e) =>
			{
				if (window == _window)
					Dispose();
			};
		}

		public void Dispose()
		{
			_wait?.Unregister(null);
			_show.Dispose();
		}

		private const int ASFW_ANY = -1;

		[DllImport("user32.dll")]
		private static extern bool AllowSetForegroundWindow(int processID);
	}
}
