using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace BitLocker.Lib
{
	/// <summary>
	/// Whether Windows runs the app when the user signs in.
	/// </summary>
	public interface IAutostart
	{
		bool IsOn { get; }

		/// <summary>Whether the app starts minimised. False if it is off.</summary>
		bool IsMinimised { get; }

		/// <summary>Whether Windows will ask for administrator rights each time.</summary>
		bool AsksForRights { get; }

		void Set(bool on, bool minimised);
	}

	/// <summary>
	/// Uses the same list as Windows' own Startup apps settings. An installed standalone app uses a scheduled task instead,
	/// because it needs administrator rights.
	/// </summary>
	public class Autostart : IAutostart
	{
		public const string StartupOption = "/startup";
		public const string MinimisedOption = "/minimised";

		private const string Name = "BitLocker Manager";

		// Replaced in tests.
		internal static string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
		// Where Windows notes that the user has switched something in that list off.
		internal static string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

		private readonly string _program;
		private readonly bool _standalone;
		private readonly bool _useTask;

		public Autostart(string program, bool standalone) : this(program, standalone, standalone && InstalledService.IsInstalledCopy)
		{
		}

		internal Autostart(string program, bool standalone, bool useTask)
		{
			_program = program;
			_standalone = standalone;
			_useTask = useTask;
		}

		public bool IsOn => GetOptions() != null;

		public bool IsMinimised => GetOptions()?.Contains(MinimisedOption) == true;

		public bool AsksForRights => _standalone && !_useTask;

		public void Set(bool on, bool minimised)
		{
			if (on && _standalone && !IsSignedInUser())
				throw new BitlockerException("The app can't run at startup, because you gave administrator rights from a different account. " +
					"Sign in to that account, or install the service instead.");

			string options = StartupOption + (minimised ? " " + MinimisedOption : "");
			if (_useTask)
			{
				if (on)
					StartupTask.Set(_program, options);
				else
					StartupTask.Remove();
				on = false; // So that it doesn't start twice.
			}
			try
			{
				using (RegistryKey run = Registry.CurrentUser.CreateSubKey(RunKey))
				{
					if (on)
						run.SetValue(Name, $"\"{_program}\" {options}");
					else
						run.DeleteValue(Name, throwOnMissingValue: false);
				}
				using (RegistryKey approved = Registry.CurrentUser.OpenSubKey(ApprovedKey, writable: true))
					approved?.DeleteValue(Name, throwOnMissingValue: false);
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException)
			{
				throw new BitlockerException("Run at startup couldn't be changed: " + ex.Message.Trim(), ex);
			}
		}

		/// <summary>Moves a choice made while using the service to a scheduled task, which doesn't ask for rights each time.</summary>
		public void Update()
		{
			if (_useTask && GetRunOptions() is string options)
				Set(true, options.Contains(MinimisedOption));
		}

		/// <summary>
		/// Removes a program from every signed-in user's list, leaving any other copy of the app there.
		/// </summary>
		internal static void RemoveForAllUsers(string program)
		{
			foreach (string user in Registry.Users.GetSubKeyNames())
			{
				try
				{
					using (RegistryKey run = Registry.Users.OpenSubKey($@"{user}\{RunKey}", writable: true))
					using (RegistryKey approved = Registry.Users.OpenSubKey($@"{user}\{ApprovedKey}", writable: true))
					{
						if (!(run?.GetValue(Name) is string command) || !command.StartsWith($"\"{program}\"", StringComparison.OrdinalIgnoreCase))
							continue;
						run.DeleteValue(Name);
						approved?.DeleteValue(Name, throwOnMissingValue: false);
					}
				}
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException)
				{
					// Another user's, when not run by the installer.
				}
			}
		}

		private string GetOptions() => (_useTask ? StartupTask.GetArguments() : null) ?? GetRunOptions();

		private static string GetRunOptions()
		{
			using (RegistryKey run = Registry.CurrentUser.OpenSubKey(RunKey))
			using (RegistryKey approved = Registry.CurrentUser.OpenSubKey(ApprovedKey))
			{
				// An odd first byte means switched off.
				bool switchedOff = approved?.GetValue(Name) is byte[] state && state.Length > 0 && (state[0] & 1) == 1;
				return switchedOff ? null : run?.GetValue(Name) as string;
			}
		}

		/// <summary>
		/// Whether this process has the same user as the desktop. A standard user can give an administrator's password
		/// instead, and then this process belongs to the administrator.
		/// </summary>
		private static bool IsSignedInUser()
		{
			if (!WTSQuerySessionInformation(IntPtr.Zero, WTS_CURRENT_SESSION, WTSUserName, out IntPtr name, out _))
				return true;
			try
			{
				return string.Equals(Marshal.PtrToStringUni(name), Environment.UserName, StringComparison.OrdinalIgnoreCase);
			}
			finally
			{
				WTSFreeMemory(name);
			}
		}

		private const int WTS_CURRENT_SESSION = -1;
		private const int WTSUserName = 5;

		[DllImport("wtsapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern bool WTSQuerySessionInformation(IntPtr server, int session, int info, out IntPtr buffer, out int length);

		[DllImport("wtsapi32.dll")]
		private static extern void WTSFreeMemory(IntPtr memory);
	}
}
