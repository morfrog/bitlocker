using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.ServiceProcess;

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
			if (args.Contains("/install"))
				Setup.Install();
			else if (args.Contains("/uninstall"))
				Setup.Uninstall();
			else if (!Environment.UserInteractive)
				ServiceBase.Run(new Service());
			else
				throw new InvalidOperationException("Windows runs this by itself. Open Bitlocker.exe instead.");
			return 0;
		}

		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		private static extern int MessageBox(IntPtr owner, string text, string caption, uint type);
	}
}
