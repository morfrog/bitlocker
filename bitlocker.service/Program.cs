using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using BitLocker.Lib;

namespace BitlockerService
{
	internal static class Program
	{
		private const uint MB_ICONERROR = 0x10;

		private static int Main(string[] args)
		{
			try
			{
				// This has to come before anything that uses a library, which is why the rest is in another method.
				TrustedFiles.Check();
				return Run(args);
			}
			catch (Exception ex) when (Environment.UserInteractive)
			{
				MessageBox(IntPtr.Zero, "The BitLocker Manager service couldn't be set up.\n\n" + ex.Message, "BitLocker Manager", MB_ICONERROR);
				return 1;
			}
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		private static int Run(string[] args)
		{
			if (args.Contains("/install") || args.Contains("/uninstall"))
				return ChangeSetup(args.Contains("/install"));
			else if (!Environment.UserInteractive)
			{
				// For the event log. Requests are answered in the language of whoever sent them.
				UserLanguage.Use(UserLanguage.English);
				ServiceBase.Run(new Service());
			}
			else
				throw new InvalidOperationException("Windows runs this by itself. Open BitlockerManager.exe instead.");
			return 0;
		}

		private static int ChangeSetup(bool install)
		{
			try
			{
				UserLanguage.Use(UserLanguage.Saved);
				if (install)
					Setup.Install();
				else
					Setup.Uninstall();
				return 0;
			}
			catch (Exception ex) when (Environment.UserInteractive)
			{
				MessageBox(IntPtr.Zero, Strings.Get("SetupFailed", ex.Message), "BitLocker Manager", MB_ICONERROR);
				return 1;
			}
		}

		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		private static extern int MessageBox(IntPtr owner, string text, string caption, uint type);
	}
}
