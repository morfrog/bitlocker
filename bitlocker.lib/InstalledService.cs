using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace BitLocker.Lib
{
	/// <summary>
	/// The names and places the app and service agree on, and how each finds out who it is talking to.
	/// </summary>
	public static class InstalledService
	{
		public const string ServiceName = "BitLockerManager";
		public const string DisplayName = "BitLocker Manager";
		public const string ServiceFile = "BitlockerService.exe";
		public const string AppFile = "BitlockerManager.exe";

		/// <summary>Only administrators can change files here, which is what makes the service safe to run as the system.</summary>
		public static string Folder { get; } = Path.Combine(
			Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "BitLocker Manager");

		/// <summary>Whether this program is running from there.</summary>
		public static bool IsInstalledCopy => string.Equals(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'), Folder,
			StringComparison.OrdinalIgnoreCase);

		/// <summary>Returns the service's process ID, 0 if it isn't running, or null if it isn't installed.</summary>
		public static int? GetProcessID()
		{
			IntPtr manager = OpenSCManager(null, null, SC_MANAGER_CONNECT);
			if (manager == IntPtr.Zero)
				throw new Win32Exception();
			try
			{
				IntPtr service = OpenService(manager, ServiceName, SERVICE_QUERY_STATUS);
				if (service == IntPtr.Zero)
				{
					int error = Marshal.GetLastWin32Error();
					return error == ERROR_SERVICE_DOES_NOT_EXIST ? (int?)null : throw new Win32Exception(error);
				}
				try
				{
					var status = new int[9]; // SERVICE_STATUS_PROCESS
					if (!QueryServiceStatusEx(service, 0, status, status.Length * 4, out _))
						throw new Win32Exception();
					return status[7];
				}
				finally
				{
					CloseServiceHandle(service);
				}
			}
			finally
			{
				CloseServiceHandle(manager);
			}
		}

		internal static int GetServerProcessID(SafePipeHandle pipe) =>
			GetNamedPipeServerProcessId(pipe, out int id) ? id : throw new Win32Exception();

		internal static int GetClientProcessID(SafePipeHandle pipe) =>
			GetNamedPipeClientProcessId(pipe, out int id) ? id : throw new Win32Exception();

		internal static string GetProcessPath(int processID)
		{
			using (SafeProcessHandle process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, processID))
			{
				var path = new StringBuilder(32768);
				int length = path.Capacity;
				if (process.IsInvalid || !QueryFullProcessImageName(process, 0, path, ref length))
					throw new Win32Exception();
				return path.ToString();
			}
		}

		private const uint SC_MANAGER_CONNECT = 1;
		private const uint SERVICE_QUERY_STATUS = 4;
		private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
		private const int ERROR_SERVICE_DOES_NOT_EXIST = 1060;

		[DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern IntPtr OpenSCManager(string machine, string database, uint access);

		[DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern IntPtr OpenService(IntPtr manager, string name, uint access);

		[DllImport("advapi32.dll", SetLastError = true)]
		private static extern bool QueryServiceStatusEx(IntPtr service, int level, [Out] int[] status, int size, out int needed);

		[DllImport("advapi32.dll")]
		private static extern bool CloseServiceHandle(IntPtr handle);

		[DllImport("kernel32.dll", SetLastError = true)]
		private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out int processID);

		[DllImport("kernel32.dll", SetLastError = true)]
		private static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe, out int processID);

		[DllImport("kernel32.dll", SetLastError = true)]
		private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, int processID);

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern bool QueryFullProcessImageName(SafeProcessHandle process, uint flags, StringBuilder path, ref int length);
	}
}
