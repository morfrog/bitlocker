using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using BitLocker.Lib;

namespace BitlockerService
{
	/// <summary>
	/// Installs the app and service without the MSI. Needs administrator rights.
	/// </summary>
	internal static class Setup
	{
		private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

		private static readonly string[] Files =
		{
			InstalledService.AppFile,
			InstalledService.AppFile + ".config",
			InstalledService.ServiceFile,
			InstalledService.ServiceFile + ".config",
			"bitlocker.lib.dll",
			"BDEWrapper.dll",
		};

		public static void Install()
		{
			bool installed = InstalledService.GetProcessID() != null;
			if (installed)
				Stop();

			// The service must run from a folder that other programs can't change.
			CopyFiles(AppDomain.CurrentDomain.BaseDirectory, InstalledService.Folder);
			if (!installed)
				Create(Path.Combine(InstalledService.Folder, InstalledService.ServiceFile));

			using (var service = new ServiceController(InstalledService.ServiceName))
			{
				service.Start();
				service.WaitForStatus(ServiceControllerStatus.Running, Timeout);
			}
		}

		/// <summary>Removes the service, but leaves the files and saved passwords.</summary>
		public static void Uninstall()
		{
			if (InstalledService.GetProcessID() == null)
				return;
			Stop();
			IntPtr manager = OpenSCManager(null, null, SC_MANAGER_CONNECT);
			IntPtr service = OpenService(manager, InstalledService.ServiceName, DELETE);
			try
			{
				if (service == IntPtr.Zero || !DeleteService(service))
					throw new Win32Exception();
			}
			finally
			{
				CloseServiceHandle(service);
				CloseServiceHandle(manager);
			}
		}

		internal static void CopyFiles(string from, string to)
		{
			if (string.Equals(Path.GetFullPath(from).TrimEnd('\\'), Path.GetFullPath(to).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
				return;

			Directory.CreateDirectory(to);
			foreach (string file in Files)
			{
				if (File.Exists(Path.Combine(from, file)))
					File.Copy(Path.Combine(from, file), Path.Combine(to, file), overwrite: true);
				else if (!file.EndsWith(".config"))
					throw new FileNotFoundException($"{file} is missing.");
			}
		}

		private static void Stop()
		{
			using (var service = new ServiceController(InstalledService.ServiceName))
			{
				if (service.Status != ServiceControllerStatus.Stopped)
				{
					service.Stop();
					service.WaitForStatus(ServiceControllerStatus.Stopped, Timeout);
				}
			}
		}

		private static void Create(string path)
		{
			IntPtr manager = OpenSCManager(null, null, SC_MANAGER_CREATE_SERVICE);
			if (manager == IntPtr.Zero)
				throw new Win32Exception();
			try
			{
				// No account means the system account. The quotes matter, as the path has spaces.
				IntPtr service = CreateService(manager, InstalledService.ServiceName, InstalledService.DisplayName, SERVICE_QUERY_STATUS,
					SERVICE_WIN32_OWN_PROCESS, SERVICE_AUTO_START, SERVICE_ERROR_NORMAL, $"\"{path}\"", null, IntPtr.Zero, "Winmgmt\0", null, null);
				if (service == IntPtr.Zero)
					throw new Win32Exception();
				CloseServiceHandle(service);
			}
			finally
			{
				CloseServiceHandle(manager);
			}
		}

		private const uint SC_MANAGER_CONNECT = 1;
		private const uint DELETE = 0x10000;
		private const uint SC_MANAGER_CREATE_SERVICE = 2;
		private const uint SERVICE_QUERY_STATUS = 4;
		private const uint SERVICE_WIN32_OWN_PROCESS = 0x10;
		private const uint SERVICE_AUTO_START = 2;
		private const uint SERVICE_ERROR_NORMAL = 1;

		[DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern IntPtr OpenSCManager(string machine, string database, uint access);

		[DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern IntPtr CreateService(IntPtr manager, string name, string displayName, uint access, uint type, uint start,
			uint error, string path, string group, IntPtr tag, string dependencies, string account, string password);

		[DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern IntPtr OpenService(IntPtr manager, string name, uint access);

		[DllImport("advapi32.dll", SetLastError = true)]
		private static extern bool DeleteService(IntPtr service);

		[DllImport("advapi32.dll")]
		private static extern bool CloseServiceHandle(IntPtr handle);
	}
}
