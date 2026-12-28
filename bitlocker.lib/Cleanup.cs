using System;
using System.IO;
using System.Security.Cryptography;

namespace BitLocker.Lib
{
	/// <summary>
	/// Removes what the app leaves outside its own folder. The installer runs this as the system when it uninstalls the app.
	/// </summary>
	public static class Cleanup
	{
		// Replaced in tests, which mustn't change what this PC runs or its keys.
		internal static Action RemoveTasks = StartupTask.RemoveForAllUsers;
		internal static Action DeleteChipKey = SecurityChip.DeleteKey;

		/// <param name="program">The app that is being removed.</param>
		/// <param name="deletePasswords">Also deletes the passwords that work in this app only, and the list of drives to lock.</param>
		public static void Run(string program, bool deletePasswords)
		{
			Try(RemoveTasks);
			Try(() => Autostart.RemoveForAllUsers(program));
			Try(UserLanguage.RemoveForAllUsers);
			if (!deletePasswords)
				return;
			Try(ProtectedFolder.Delete);
			Try(DeleteChipKey);
		}

		// One failure shouldn't stop the rest, and nobody is there to be told.
		private static void Try(Action action)
		{
			try
			{
				action();
			}
			catch (Exception ex) when (ex is BitlockerException || ex is IOException || ex is UnauthorizedAccessException
				|| ex is System.Security.SecurityException || ex is CryptographicException || ex is PlatformNotSupportedException)
			{
			}
		}
	}
}
