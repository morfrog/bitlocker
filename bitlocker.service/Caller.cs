using System;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using BitLocker.Lib;

namespace BitlockerService
{
	internal static class Caller
	{
		/// <summary>
		/// Whether a process is the app installed beside this service, and signed by the same publisher if this is a signed
		/// build. This keeps other programs out, but one running as the same user could still tamper with the app itself.
		/// </summary>
		public static bool IsOurApp(int processID)
		{
			try
			{
				return IsOurApp(InstalledService.GetProcessPath(processID), Assembly.GetExecutingAssembly().Location);
			}
			catch (Win32Exception)
			{
				return false; // It has already closed.
			}
		}

		internal static bool IsOurApp(string caller, string service)
		{
			return string.Equals(caller, Path.Combine(Path.GetDirectoryName(service), InstalledService.AppFile), StringComparison.OrdinalIgnoreCase)
				&& (!TrustedFiles.IsSigned(service) || TrustedFiles.HasSameSigner(caller, service));
		}
	}
}
