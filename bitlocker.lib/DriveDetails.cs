using System;
using System.Runtime.Serialization;

namespace BitLocker.Lib
{
	/// <summary>
	/// A drive's state at the time it was read. The service sends this to the app, so it must not hold any secrets.
	/// </summary>
	[DataContract]
	public class DriveDetails
	{
		internal DriveDetails()
		{
		}

		/// <summary>Copies only the details, so that a drive the service can act on isn't sent itself.</summary>
		internal DriveDetails(DriveDetails other)
		{
			DeviceID = other.DeviceID;
			Name = other.Name;
			Size = other.Size;
			Status = other.Status;
			Locked = other.Locked;
			CanLock = other.CanLock;
			AutoUnlock = other.AutoUnlock;
			LocksAtStartup = other.LocksAtStartup;
			StartupLockFailed = other.StartupLockFailed;
			HasPassword = other.HasPassword;
			HasAppPassword = other.HasAppPassword;
			HasPasswordText = other.HasPasswordText;
			RecoveryKeyID = other.RecoveryKeyID;
			RecoveryKeyBackedUp = other.RecoveryKeyBackedUp;
		}

		[DataMember]
		public string DeviceID { get; protected set; }

		[DataMember]
		public string Name { get; protected set; }

		/// <summary>Size in bytes, or null if it could not be found.</summary>
		[DataMember]
		public ulong? Size { get; protected set; }

		public string SizeText => Size.HasValue ? Bitlocker.FormatSize(Size.Value) : "";

		[DataMember]
		public string Status { get; protected set; }

		[DataMember]
		public bool Locked { get; protected set; }

		[DataMember]
		public bool CanLock { get; protected set; }

		/// <summary>Whether Windows unlocks this drive by itself. Always false while the drive is locked.</summary>
		[DataMember]
		public bool AutoUnlock { get; protected set; }

		/// <summary>
		/// Whether the drive is locked each time Windows starts, which stands in for turning off auto-unlock.
		/// </summary>
		[DataMember]
		public bool LocksAtStartup { get; protected set; }

		/// <summary>Whether the drive is open because it was in use when it should have been locked at startup.</summary>
		[DataMember]
		public bool StartupLockFailed { get; protected set; }

		public string AutoUnlockText => LocksAtStartup ? Strings.Get("LocksAtStartup") : AutoUnlock ? Strings.Get("On") : "";

		/// <summary>Whether turning off auto-unlock has anything to do.</summary>
		public bool CanDisableAutoUnlock => AutoUnlock && (Bitlocker.EditionCanDisableAutoUnlock || !LocksAtStartup);

		/// <summary>Whether the drive itself has a password, which works anywhere.</summary>
		[DataMember]
		public bool HasPassword { get; protected set; }

		/// <summary>
		/// Whether a password works in this app only, by decrypting a recovery key saved on this PC.
		/// </summary>
		[DataMember]
		public bool HasAppPassword { get; protected set; }

		/// <summary>Whether any password opens the drive in this app.</summary>
		public bool HasPasswordOrAppPassword => HasPassword || HasAppPassword;

		/// <summary>Yes, No or This app only, or blank if the drive isn't encrypted or this could not be read.</summary>
		[DataMember]
		public string HasPasswordText { get; protected set; }

		public bool HasRecoveryKey => RecoveryKeyID != null;

		/// <summary>The first part of the recovery key's ID, which is how Microsoft accounts list it. Not secret.</summary>
		[DataMember]
		public string RecoveryKeyID { get; protected set; }

		/// <summary>
		/// When Windows last logged saving the recovery key to a Microsoft account, or null if there is no record.
		/// The log is limited in size and doesn't show whether the key has since been removed from the account.
		/// </summary>
		[DataMember]
		public DateTime? RecoveryKeyBackedUp { get; protected set; }

		/// <summary>
		/// Whether a password can be set. A password for this app only needs a recovery key, and can be replaced.
		/// </summary>
		public bool CanSetPassword => CanLock && !HasPassword && (Bitlocker.EditionCanAddPasswords || HasRecoveryKey);

		/// <summary>
		/// The shortest password to accept. BitLocker's default is 8, and Windows reports an error if group policy asks
		/// for more. One for this app only protects a file that could be copied and guessed at, so it should be longer.
		/// </summary>
		public int MinimumPasswordLength => Bitlocker.EditionCanAddPasswords ? 8 : 12;
	}
}
