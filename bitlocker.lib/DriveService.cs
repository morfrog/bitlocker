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

		void DisableAutoUnlock(string deviceID);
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

		/// <summary>Makes sure that the folder for saved files is ours. For a standalone app.</summary>
		public static void PrepareStandalone()
		{
			try
			{
				ProtectedFolder.Prepare();
			}
			catch (Exception ex) when (ProtectedFolder.IsFileFailure(ex))
			{
				// Using the folder will show what's wrong.
			}
		}

		public List<DriveDetails> GetDrives() => Bitlocker.GetDrives().Select(d => new DriveDetails(d)).ToList();

		public void Unlock(string deviceID, string passwordOrRecoveryKey) => Find(deviceID).Unlock(passwordOrRecoveryKey);

		public void Lock(string deviceID) => Find(deviceID).Lock();

		public void SetPassword(string deviceID, string password, string proof = null)
		{
			Bitlocker.Drive drive = Find(deviceID);
			if (password.Length < drive.MinimumPasswordLength)
				throw new BitlockerException(Strings.Get("UseAtLeast", drive.MinimumPasswordLength));
			CheckOwner(drive, proof);
			drive.SetPassword(password);
		}

		public void RemoveAppPassword(string deviceID, string recoveryKey) => Find(deviceID).RemoveAppPassword(recoveryKey);

		public void DisableAutoUnlock(string deviceID) => Find(deviceID).DisableAutoUnlock();

		private void CheckOwner(Bitlocker.Drive drive, string proof)
		{
			if (NeedsProof)
				drive.CheckOwner(proof);
		}

		private static Bitlocker.Drive Find(string deviceID)
		{
			return Bitlocker.GetDrives().FirstOrDefault(d => string.Equals(d.DeviceID, deviceID, StringComparison.OrdinalIgnoreCase))
				?? throw new BitlockerException(Strings.Get("Disconnected"));
		}
	}
}
