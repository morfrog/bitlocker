using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Principal;
using System.Threading;
using System.Windows;
using BitLocker.Lib;
using Microsoft.Win32;

namespace Bitlocker
{
	internal enum LaunchMode
	{
		/// <summary>Ask the service to do the work.</summary>
		UseService,

		/// <summary>Do the work in this process, which has administrator rights.</summary>
		Standalone,

		/// <summary>Standalone was chosen, but needs administrator rights.</summary>
		StandaloneNeedsAdministrator,

		/// <summary>Nothing is installed, so ask whether to install the service or run standalone.</summary>
		AskWhichMode,

		/// <summary>The service is installed but stopped.</summary>
		AskToStartService,

		/// <summary>The service won't accept this copy of the app, so ask whether to install it over the other one.</summary>
		AskToReplaceInstalled,
	}

	/// <summary>
	/// Decides whether the app uses the service or runs standalone, and gets administrator rights when they're needed.
	/// </summary>
	internal static class Launcher
	{
		private const string Title = "BitLocker Manager";
		// The installer uses these.
		private const string CleanupOption = "/cleanup";
		private const string DeletePasswordsOption = "/deletepasswords";
		private const int Cancelled = 1223; // The user said no to the administrator prompt.

		private static string Program => Assembly.GetExecutingAssembly().Location;

		private static string ServiceProgram => Path.Combine(Path.GetDirectoryName(Program), InstalledService.ServiceFile);

		public static void Start(Application app, string[] args)
		{
			try
			{
				if (args.Contains(CleanupOption))
				{
					Cleanup.Run(Program, args.Contains(DeletePasswordsOption));
					app.Shutdown();
					return;
				}

				bool atStartup = args.Contains(Autostart.StartupOption);
				bool minimised = args.Contains(Autostart.MinimisedOption);
				string name = SingleInstance.GetName(Program);
				// Checked first, so that opening it again never asks for administrator rights.
				MainWindow window = SingleInstance.IsRunning(name, show: !atStartup) ? null : Open(atStartup, minimised);
				SingleInstance instance = window == null ? null : SingleInstance.Claim(name);
				if (instance == null)
					app.Shutdown();
				else
				{
					instance.Watch(window);
					if (minimised)
						window.WindowState = WindowState.Minimized;
					window.Show();
				}
			}
			catch (Exception ex) when (ex is Win32Exception || ex is BitlockerException)
			{
				MessageBox.Show(ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Error);
				app.Shutdown(1);
			}
		}

		internal static LaunchMode Choose(int? serviceProcessID, bool isInstalledCopy, bool isAdministrator, bool standaloneInstalled,
			bool canInstallService)
		{
			if (serviceProcessID != null)
			{
				return !isInstalledCopy ? LaunchMode.AskToReplaceInstalled
					: serviceProcessID == 0 ? LaunchMode.AskToStartService
					: LaunchMode.UseService;
			}
			// Started as administrator with no service: that is what standalone needs, so there's nothing to ask.
			if (isAdministrator)
				return LaunchMode.Standalone;
			return standaloneInstalled || !canInstallService ? LaunchMode.StandaloneNeedsAdministrator : LaunchMode.AskWhichMode;
		}

		private static LaunchMode Choose() => Choose(InstalledService.GetProcessID(), InstalledService.IsInstalledCopy, IsAdministrator(),
			IsStandaloneInstalled(), File.Exists(ServiceProgram));

		private static MainWindow Open(bool atStartup, bool minimised)
		{
			LaunchMode mode = Choose();
			// The service may still be starting.
			for (int i = 0; i < 30 && atStartup && mode == LaunchMode.AskToStartService; i++)
			{
				Thread.Sleep(1000);
				mode = Choose();
			}
			if (atStartup)
			{
				// Nobody asked for the app just now, so don't greet them with questions about installing it.
				if (mode == LaunchMode.AskToReplaceInstalled)
					return null;
				if (mode == LaunchMode.AskWhichMode)
					mode = LaunchMode.StandaloneNeedsAdministrator;
			}

			switch (mode)
			{
				case LaunchMode.UseService:
					return new MainWindow(new ServiceClient(), new Autostart(Program, standalone: false));

				case LaunchMode.Standalone:
					DriveService.PrepareStandalone();
					var autostart = new Autostart(Program, standalone: true);
					autostart.Update();
					return new MainWindow(new DriveService(), autostart, atStartup ? DriveService.LockAtStartup : (Action)null);

				case LaunchMode.StandaloneNeedsAdministrator:
					RestartAsAdministrator(atStartup, minimised);
					return null;

				case LaunchMode.AskToStartService:
					if (Ask("The BitLocker Manager service isn't running. Start it now?", MessageBoxButton.OKCancel) == MessageBoxResult.OK)
						InstallService();
					return null;

				case LaunchMode.AskToReplaceInstalled:
					MessageBoxResult replace = !File.Exists(ServiceProgram) ? MessageBoxResult.No
						: Ask("BitLocker Manager is already installed, and its service only works with the installed app.\n\n" +
							"Yes: replace the installed app and service with this copy.\nNo: open the installed app.", MessageBoxButton.YesNoCancel);
					if (replace == MessageBoxResult.Yes)
						InstallService();
					else if (replace == MessageBoxResult.No)
						OpenInstalled();
					return null;

				default:
					MessageBoxResult install = Ask("Install the BitLocker Manager service?\n\n" +
						"Yes: install it. After that, the app doesn't need administrator rights.\n" +
						"No: run without it. The app needs administrator rights every time.", MessageBoxButton.YesNoCancel);
					if (install == MessageBoxResult.Yes)
						InstallService();
					else if (install == MessageBoxResult.No)
						RestartAsAdministrator(atStartup, minimised);
					return null;
			}
		}

		private static MessageBoxResult Ask(string text, MessageBoxButton buttons) =>
			MessageBox.Show(text, Title, buttons, MessageBoxImage.Question);

		private static void InstallService()
		{
			using (Process setup = RunAsAdministrator(ServiceProgram, "/install"))
			{
				if (setup == null)
					return;
				setup.WaitForExit();
				if (setup.ExitCode == 0) // It explains any failure itself.
					OpenInstalled();
			}
		}

		private static void OpenInstalled() => Process.Start(Path.Combine(InstalledService.Folder, InstalledService.AppFile))?.Dispose();

		/// <summary>Opens another copy as administrator. This one should then close.</summary>
		private static void RestartAsAdministrator(bool atStartup, bool minimised) => RunAsAdministrator(Program,
			(atStartup ? Autostart.StartupOption + " " : "") + (minimised ? Autostart.MinimisedOption : ""))?.Dispose();

		private static Process RunAsAdministrator(string path, string arguments)
		{
			try
			{
				return Process.Start(new ProcessStartInfo(path, arguments) { UseShellExecute = true, Verb = "runas" });
			}
			catch (Win32Exception ex) when (ex.NativeErrorCode == Cancelled)
			{
				return null;
			}
		}

		private static bool IsAdministrator()
		{
			using (WindowsIdentity user = WindowsIdentity.GetCurrent())
				return new WindowsPrincipal(user).IsInRole(WindowsBuiltInRole.Administrator);
		}

		// Written by the installer.
		private static bool IsStandaloneInstalled() => InstalledService.IsInstalledCopy
			&& Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\BitLocker Manager", "Mode", null) as string == "standalone";
	}
}
