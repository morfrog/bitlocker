using System;
using System.Collections.Generic;
using BDEWrapper;

namespace Bitlocker.Tests
{
	/// <summary>
	/// A drive that answers like Windows would, without touching a real one.
	/// </summary>
	internal class FakeDrive : EncryptedDrive
	{
		public static readonly List<string> Log = new List<string>();

		private readonly string _letter;

		public FakeDrive(string letter)
		{
			_letter = letter;
		}

		public bool IsLocked;
		public bool AutoUnlock;
		public bool KeepsAutoUnlock;
		public bool LocksOnlyWithoutAutoUnlock;
		public bool InUse;
		public bool Unreadable;
		public OperationResults LockResult = OperationResults.S_OK;
		public string Passphrase;
		public Guid? RecoveryKeyID;
		public string RecoveryKey;
		public ConversionStatus Conversion = ConversionStatus.FullyEncrypted;
		public ProtectionStatus Protection = ProtectionStatus.ProtectionOn;
		public OperationResults SetPassphraseResult = OperationResults.S_OK;
		public OperationResults DisableAutoUnlockResult = OperationResults.S_OK;
		public OperationResults GetRecoveryKeyResult = OperationResults.S_OK;

		public override string DeviceID => $@"\\?\Volume{{{_letter}}}\";

		public override string PersistentVolumeID => "id of " + _letter;

		public override string DriveLetter => _letter;

		public override LockedStatus LockStatus => Unreadable
			? throw new ArgumentException("unreadable")
			: IsLocked ? LockedStatus.Locked : LockedStatus.Unlocked;

		public override ProtectionStatus ProtectionStatus => IsLocked ? ProtectionStatus.ProtectionUnknown : Protection;

		public override List<KeyProtector> KeyProtectors
		{
			get
			{
				var protectors = new List<KeyProtector>();
				if (Passphrase != null)
					protectors.Add(new FakeProtector(this, KeyProtectorType.Passphrase, Guid.NewGuid()));
				if (RecoveryKeyID != null)
					protectors.Add(new FakeProtector(this, KeyProtectorType.NumericalPassword, RecoveryKeyID.Value));
				if (AutoUnlock)
					protectors.Add(new FakeProtector(this, KeyProtectorType.ExternalKey, Guid.NewGuid()));
				return protectors;
			}
		}

		public override OperationResults GetConversionStatus(out ConversionStatus status)
		{
			status = Conversion;
			return IsLocked ? OperationResults.FVE_E_LOCKED_VOLUME : OperationResults.S_OK;
		}

		public override OperationResults UnlockWithPassphrase(string passphrase)
		{
			Log.Add($"{_letter} password {passphrase}");
			return Unlock(Passphrase, passphrase);
		}

		public override OperationResults UnlockWithNumericalPassword(string numericalPassword)
		{
			Log.Add($"{_letter} key {numericalPassword}");
			return Unlock(RecoveryKey, numericalPassword);
		}

		public override OperationResults Lock(bool forceDismount)
		{
			Assert(!forceDismount, "the app must never force a drive closed");
			if (InUse)
				return OperationResults.E_ACCESSDENIED;
			if (LocksOnlyWithoutAutoUnlock && AutoUnlock)
				return OperationResults.FVE_E_AUTO_UNLOCK_PREVENTS_LOCK;
			if (LockResult != OperationResults.S_OK)
				return LockResult;
			Log.Add($"{_letter} lock");
			IsLocked = true;
			return OperationResults.S_OK;
		}

		public override OperationResults IsAutoUnlockEnabled(out bool enabled)
		{
			enabled = !IsLocked && AutoUnlock;
			return IsLocked ? OperationResults.FVE_E_LOCKED_VOLUME : OperationResults.S_OK;
		}

		public override OperationResults DisableAutoUnlock()
		{
			if (DisableAutoUnlockResult != OperationResults.S_OK)
				return DisableAutoUnlockResult;
			Log.Add($"{_letter} auto-unlock off");
			AutoUnlock = false;
			return OperationResults.S_OK;
		}

		public override OperationResults ProtectKeyWithPassphrase(string passphrase, out string id)
		{
			id = null;
			if (SetPassphraseResult == OperationResults.S_OK)
			{
				Log.Add($"{_letter} set {passphrase}");
				Passphrase = passphrase;
			}
			return SetPassphraseResult;
		}

		private OperationResults Unlock(string expected, string actual)
		{
			if (expected == null)
				return OperationResults.FVE_E_PROTECTOR_NOT_FOUND;
			if (expected != actual)
				return OperationResults.FVE_E_FAILED_AUTHENTICATION;
			IsLocked = false;
			return OperationResults.S_OK;
		}

		private static void Assert(bool condition, string message)
		{
			if (!condition)
				throw new InvalidOperationException(message);
		}

		private class FakeProtector : KeyProtector
		{
			private readonly FakeDrive _drive;

			public FakeProtector(FakeDrive drive, KeyProtectorType type, Guid id) : base(drive, id.ToString("B"))
			{
				_drive = drive;
				Type = type;
			}

			public override KeyProtectorType Type { get; }

			public override OperationResults GetNumericalPassword(out string numericalPassword)
			{
				numericalPassword = _drive.RecoveryKey;
				return _drive.GetRecoveryKeyResult;
			}
		}
	}
}
