using System;
using System.Collections.Generic;
using System.Linq;

namespace BitLocker.Lib
{
	/// <summary>
	/// Everything the app can ask for. Drives are identified by DeviceID. Failures throw BitlockerException.
	/// </summary>
	public interface IDriveService
	{
		/// <summary>
		/// Whether changes that could let someone else open a drive need proof: its current password or a recovery key.
		/// </summary>
		bool NeedsProof { get; }

		List<DriveDetails> GetDrives();
		void Unlock(string deviceID, string passwordOrRecoveryKey);
		void Lock(string deviceID);
		void SetPassword(string deviceID, string password, string proof = null);

		/// <summary>Deletes the password that works in this app only. Always needs the drive's recovery key.</summary>
		void RemoveAppPassword(string deviceID, string recoveryKey);

		/// <returns>Whether the drive will be locked at startup instead, because Windows refused.</returns>
		bool DisableAutoUnlock(string deviceID);
		void StopLockingAtStartup(string deviceID, string proof = null);
	}

	/// <summary>
	/// Does the work directly, which needs administrator rights. The Windows service uses this, and so does the app without it.
	/// </summary>
	public class DriveService : IDriveService
	{
		/// <param name="needsProof">
		/// Whether to check for proof. The service does, because anyone signed in can ask it to do things. A standalone app
		/// doesn't, because only an administrator can run it.
		/// </param>
		public DriveService(bool needsProof = false)
		{
			NeedsProof = needsProof;
		}

		public bool NeedsProof { get; }

		/// <summary>Locks the drives chosen for that. For a standalone app that Windows ran at startup.</summary>
		public static void LockAtStartup() => StartupLock.LockAll();

		/// <summary>Updates what earlier versions saved. For a standalone app.</summary>
		public static void PrepareStandalone() => StartupTask.ReplaceOldTasks();

		public List<DriveDetails> GetDrives() => Bitlocker.GetDrives().Select(d => new DriveDetails(d)).ToList();

		public void Unlock(string deviceID, string passwordOrRecoveryKey) => Find(deviceID).Unlock(passwordOrRecoveryKey);

		public void Lock(string deviceID) => Find(deviceID).Lock();

		public void SetPassword(string deviceID, string password, string proof = null)
		{
			Bitlocker.Drive drive = Find(deviceID);
			if (password.Length < drive.MinimumPasswordLength)
				throw new BitlockerException($"Use at least {drive.MinimumPasswordLength} characters.");
			CheckOwner(drive, proof);
			drive.SetPassword(password);
		}

		public void RemoveAppPassword(string deviceID, string recoveryKey) => Find(deviceID).RemoveAppPassword(recoveryKey);

		public bool DisableAutoUnlock(string deviceID) => Find(deviceID).DisableAutoUnlock();

		public void StopLockingAtStartup(string deviceID, string proof = null)
		{
			Bitlocker.Drive drive = Find(deviceID);
			CheckOwner(drive, proof);
			drive.StopLockingAtStartup();
		}

		private void CheckOwner(Bitlocker.Drive drive, string proof)
		{
			if (NeedsProof)
				drive.CheckOwner(proof);
		}

		private static Bitlocker.Drive Find(string deviceID)
		{
			return Bitlocker.GetDrives().FirstOrDefault(d => string.Equals(d.DeviceID, deviceID, StringComparison.OrdinalIgnoreCase))
				?? throw new BitlockerException("The drive is no longer connected.");
		}
	}
}
