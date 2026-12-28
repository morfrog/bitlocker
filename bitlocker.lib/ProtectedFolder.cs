using System;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Xml.Linq;

namespace BitLocker.Lib
{
	/// <summary>
	/// The folder for the service's files. Only administrators and Windows can open it.
	/// </summary>
	internal static class ProtectedFolder
	{
		// Named before the app was renamed. Changing this, or the key name in SecurityChip, would lose saved passwords.
		internal static string Path = System.IO.Path.Combine(
			Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "BitLocker drives");

		// Replaced in tests, which don't run as administrator.
		internal static Func<DirectorySecurity> Security = AdministratorsOnly;

		public static string GetFile(string name) => System.IO.Path.Combine(Path, name);

		public static void Save(string name, XElement contents)
		{
			DirectorySecurity security = Security();
			if (security == null)
			{
				Directory.CreateDirectory(Path);
			}
			else
			{
				Directory.CreateDirectory(Path, security);
				// Any user can create folders here, so don't trust the permissions of one that already existed.
				Directory.SetAccessControl(Path, security);
			}

			// Write to another file first, so a failure can't damage the one already there.
			string path = GetFile(name);
			string temporary = path + ".new";
			contents.Save(temporary);
			if (File.Exists(path))
				File.Replace(temporary, path, null);
			else
				File.Move(temporary, path);
		}

		public static void Delete()
		{
			var folder = new DirectoryInfo(Path);
			// Any user could have made a link here instead, to have something else deleted.
			if (folder.Exists && (folder.Attributes & FileAttributes.ReparsePoint) == 0)
				folder.Delete(recursive: true);
		}

		public static bool IsFileFailure(Exception ex)
		{
			return ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException
				|| ex is PrivilegeNotHeldException;
		}

		internal static DirectorySecurity AdministratorsOnly()
		{
			var administrators = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
			var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
			var security = new DirectorySecurity();
			security.SetOwner(administrators);
			security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
			foreach (SecurityIdentifier account in new[] { administrators, system })
			{
				security.AddAccessRule(new FileSystemAccessRule(account, FileSystemRights.FullControl,
					InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
			}
			return security;
		}
	}
}
