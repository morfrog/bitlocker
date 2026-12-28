using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace BitLocker.Lib
{
	/// <summary>
	/// The key that Windows saves to open a drive by itself. Windows Home refuses to turn off auto-unlock, but without this
	/// key it can't open the drive, and counts auto-unlock as off. Microsoft doesn't document where it is saved.
	/// </summary>
	internal static class AutoUnlockKey
	{
		private const string KeysPath = @"SYSTEM\CurrentControlSet\Control\FVEAutoUnlock";
		private const string ValueName = "Data";

		// Replaced in tests.
		internal static Func<string, byte[]> Delete = DeleteSaved;
		internal static Action<string, byte[]> Restore = Save;

		/// <param name="volumeID">The drive's PersistentVolumeID.</param>
		/// <returns>What was deleted, for Restore, or null if nothing was.</returns>
		internal static byte[] DeleteSaved(string volumeID)
		{
			// This becomes part of a path, so make sure it's only an ID.
			if (!Guid.TryParseExact(volumeID, "B", out Guid id))
				return null;
			EnablePrivileges();
			if (RegOpenKeyEx(HKEY_LOCAL_MACHINE, GetPath(id), REG_OPTION_BACKUP_RESTORE, KEY_READ | KEY_WRITE | DELETE, out SafeRegistryHandle handle) != 0)
				return null;
			using (RegistryKey key = RegistryKey.FromHandle(handle))
			{
				// Anything else isn't what this expects, so leave it alone.
				if (key.SubKeyCount > 0 || key.ValueCount != 1 || !(key.GetValue(ValueName) is byte[] saved))
					return null;
				return NtDeleteKey(handle) == 0 ? saved : null;
			}
		}

		internal static void Save(string volumeID, byte[] saved)
		{
			EnablePrivileges();
			int error = RegCreateKeyEx(HKEY_LOCAL_MACHINE, GetPath(Guid.ParseExact(volumeID, "B")), 0, null, REG_OPTION_BACKUP_RESTORE,
				KEY_READ | KEY_WRITE, IntPtr.Zero, out SafeRegistryHandle handle, out _);
			if (error != 0)
				throw new BitlockerException(new Win32Exception(error).Message);
			using (RegistryKey key = RegistryKey.FromHandle(handle))
				key.SetValue(ValueName, saved, RegistryValueKind.Binary);
		}

		private static string GetPath(Guid id) => $@"{KeysPath}\{id:B}";

		/// <summary>Only Windows itself can open the keys, but administrators may use these privileges to get past that.</summary>
		private static void EnablePrivileges()
		{
			using (var process = System.Diagnostics.Process.GetCurrentProcess())
			{
				if (!OpenProcessToken(process.Handle, TOKEN_QUERY | TOKEN_ADJUST_PRIVILEGES, out SafeAccessTokenHandle token))
					return;
				using (token)
				{
					foreach (string name in new[] { "SeBackupPrivilege", "SeRestorePrivilege" })
					{
						var privilege = new TOKEN_PRIVILEGES { Count = 1, Attributes = SE_PRIVILEGE_ENABLED };
						if (LookupPrivilegeValue(null, name, out privilege.Luid))
							AdjustTokenPrivileges(token, false, ref privilege, 0, IntPtr.Zero, IntPtr.Zero);
					}
				}
			}
		}

		private static readonly IntPtr HKEY_LOCAL_MACHINE = new IntPtr(unchecked((int)0x80000002));
		private const int REG_OPTION_BACKUP_RESTORE = 4;
		private const int KEY_READ = 0x20019;
		private const int KEY_WRITE = 0x20006;
		private const int DELETE = 0x10000;
		private const int TOKEN_QUERY = 8;
		private const int TOKEN_ADJUST_PRIVILEGES = 0x20;
		private const int SE_PRIVILEGE_ENABLED = 2;

		[StructLayout(LayoutKind.Sequential, Pack = 4)]
		private struct TOKEN_PRIVILEGES
		{
			public int Count;
			public long Luid;
			public int Attributes;
		}

		[DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
		private static extern int RegOpenKeyEx(IntPtr root, string path, int options, int access, out SafeRegistryHandle key);

		[DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
		private static extern int RegCreateKeyEx(IntPtr root, string path, int reserved, string type, int options, int access,
			IntPtr security, out SafeRegistryHandle key, out int disposition);

		[DllImport("ntdll.dll")]
		private static extern int NtDeleteKey(SafeRegistryHandle key);

		[DllImport("advapi32.dll", SetLastError = true)]
		private static extern bool OpenProcessToken(IntPtr process, int access, out SafeAccessTokenHandle token);

		[DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern bool LookupPrivilegeValue(string system, string name, out long luid);

		[DllImport("advapi32.dll", SetLastError = true)]
		private static extern bool AdjustTokenPrivileges(SafeAccessTokenHandle token, bool disableAll, ref TOKEN_PRIVILEGES privileges,
			int size, IntPtr previous, IntPtr previousSize);
	}
}
