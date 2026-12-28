using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using BDEWrapper;
using BitLocker.Lib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Lib = BitLocker.Lib.Bitlocker;

namespace Bitlocker.Tests
{
	[TestClass]
	public class LibraryTests : TestDrives
	{
		private static string ErrorFrom(Action action) => Assert.ThrowsException<BitlockerException>(action).Message;

		[TestMethod]
		public void RecoveryKeysAreRecognised()
		{
			Assert.AreEqual(RecoveryKeyOfQ, Lib.NormalizeRecoveryKey($" {RecoveryKeyOfQ} "));
			Assert.AreEqual(RecoveryKeyOfQ, Lib.NormalizeRecoveryKey(RecoveryKeyOfQ.Replace("-", "")));
			Assert.AreEqual(RecoveryKeyOfQ, Lib.NormalizeRecoveryKey(RecoveryKeyOfQ.Replace("-", " ")));
			Assert.IsNull(Lib.NormalizeRecoveryKey(new string('1', 47)));
			Assert.IsNull(Lib.NormalizeRecoveryKey("an ordinary password"));
		}

		[TestMethod]
		public void SizesAreReadable()
		{
			Assert.AreEqual("512 bytes", Lib.FormatSize(512));
			Assert.AreEqual((1.5).ToString("0.0") + " KB", Lib.FormatSize(1536));
			Assert.AreEqual("932 GB", Lib.FormatSize(1000435875840));
			Assert.AreEqual("", Read(S).SizeText);
		}

		[TestMethod]
		public void HasPasswordIsBlankWhenUnsure()
		{
			string Describe(params KeyProtectorType[] types) => Lib.DescribeHasPassword(types);
			Assert.AreEqual("Yes", Describe(KeyProtectorType.Passphrase, KeyProtectorType.UnknownOrOtherProtectorType));
			Assert.AreEqual("No", Describe(KeyProtectorType.NumericalPassword, KeyProtectorType.ExternalKey));
			Assert.AreEqual("", Describe());
			Assert.AreEqual("", Describe(KeyProtectorType.NumericalPassword, KeyProtectorType.UnknownOrOtherProtectorType));
		}

		[TestMethod]
		public void DrivesAreDescribed()
		{
			CollectionAssert.AreEqual(new[] { "E:", "F:", "G:", "Q:", "R:", "S:" }, Lib.GetDrives().Select(d => d.Name).ToList());

			Lib.Drive locked = Read(E);
			Assert.AreEqual("Locked", locked.Status);
			Assert.AreEqual("Yes", locked.HasPasswordText, "should be read while locked");
			Assert.IsFalse(locked.CanLock || locked.AutoUnlock || locked.CanSetPassword);

			Lib.Drive open = Read(Q);
			Assert.AreEqual("Unlocked", open.Status);
			Assert.AreEqual("AAAA1111", open.RecoveryKeyID);
			Assert.AreEqual(new DateTime(2026, 12, 26, 8, 14, 0), open.RecoveryKeyBackedUp);
			Assert.IsTrue(open.CanLock && open.AutoUnlock);
			Assert.IsNull(Read(R).RecoveryKeyBackedUp);
		}

		[TestMethod]
		public void UnencryptedAndSuspendedDrivesCannotBeLocked()
		{
			Q.Conversion = ConversionStatus.FullyDecrypted;
			Q.Protection = R.Protection = ProtectionStatus.ProtectionOff;
			Assert.AreEqual("Not encrypted", Read(Q).Status);
			Assert.AreEqual("Unlocked (protection off)", Read(R).Status);
			Assert.IsFalse(Read(Q).CanLock || Read(R).CanLock);
		}

		[TestMethod]
		public void TheWindowsDriveCannotBeLockedOrGivenAPassword()
		{
			var windows = new FakeDrive(Environment.SystemDirectory.Substring(0, 2));
			Lib.ReadDrives = () => new[] { windows };
			Assert.IsFalse(Read(windows).CanLock || Read(windows).CanSetPassword);
		}

		[TestMethod]
		public void OneUnreadableDriveDoesNotHideTheOthers()
		{
			F.Unreadable = true;
			Assert.AreEqual("Unknown", Read(F).Status);
			Assert.AreEqual(6, Lib.GetDrives().Count);
		}

		[TestMethod]
		public void MissingAdminRightsAreExplained()
		{
			FailReads = true;
			StringAssert.Contains(ErrorFrom(() => Lib.GetDrives()), "Administrator rights");
		}

		[TestMethod]
		public void UnlockUsesAPasswordOrRecoveryKey()
		{
			Assert.AreEqual("That password is incorrect.", ErrorFrom(() => Read(E).Unlock("wrong")));
			Read(E).Unlock(SharedPassword);
			Assert.IsFalse(E.IsLocked);

			Q.IsLocked = true;
			Read(Q).Unlock(RecoveryKeyOfQ.Replace("-", ""));
			AssertLog("E: password wrong", $"E: password {SharedPassword}", $"Q: key {RecoveryKeyOfQ}");
		}

		[TestMethod]
		public void MistypedRecoveryKeysAreExplained()
		{
			string tooShort = RecoveryKeyOfQ.Substring(1);
			StringAssert.EndsWith(ErrorFrom(() => Read(E).Unlock(tooShort)), "it should have 48 digits, but this has 47.");
			StringAssert.EndsWith(ErrorFrom(() => Read(E).Unlock(RecoveryKeyOfQ + "1")), "but this has 49.");
			StringAssert.EndsWith(ErrorFrom(() => Read(E).Unlock(RecoveryKeyOfQ.Replace("-", "--"))), "eight groups of six digits.");
			Assert.AreEqual("That password is incorrect.", ErrorFrom(() => Read(E).Unlock("1234567890")));
			Assert.AreEqual("That password is incorrect.", ErrorFrom(() => Read(E).Unlock(tooShort + "x")));

			E.Passphrase = tooShort;
			Read(E).Unlock(tooShort);
			Assert.IsFalse(E.IsLocked, "a password can look like that");
		}

		[TestMethod]
		public void MissingKeysAreExplained()
		{
			R.IsLocked = true;
			StringAssert.Contains(ErrorFrom(() => Read(R).Unlock("a password")), "doesn't have a password");
			StringAssert.Contains(ErrorFrom(() => Read(E).Unlock(RecoveryKeyOfQ)), "doesn't have a recovery key");
		}

		[TestMethod]
		public void LockingADriveInUseFails()
		{
			Q.InUse = true;
			StringAssert.Contains(ErrorFrom(() => Read(Q).Lock()), "in use");
			Users[Q.DeviceID] = new[] { "TGitCache.exe", "cmd.exe", "CMD.exe" }.Select(n => new DriveUser { Name = n }).ToList();
			StringAssert.Contains(ErrorFrom(() => Read(Q).Lock()), "in use by TGitCache.exe, cmd.exe.");
			Assert.IsFalse(Q.IsLocked);

			Q.InUse = false;
			Q.LockResult = OperationResults.FVE_E_AUTO_UNLOCK_PREVENTS_LOCK;
			string error = ErrorFrom(() => Read(Q).Lock());
			StringAssert.Contains(error, "0x80310097");
			Assert.IsFalse(error.Contains("TGitCache"), "that isn't why");
		}

		[TestMethod]
		public void AutoUnlockStaysOnWithoutAnotherWayIn()
		{
			StringAssert.Contains(ErrorFrom(() => Read(S).DisableAutoUnlock()), "Set a password first");
			Lib.EditionCanAddPasswords = false;
			Assert.IsFalse(ErrorFrom(() => Read(S).DisableAutoUnlock()).Contains("Set a password"));
			Assert.IsTrue(S.AutoUnlock);

			Read(R).DisableAutoUnlock();
			Assert.IsFalse(R.AutoUnlock);
		}

		[TestMethod]
		public void AutoUnlockIsTurnedOffOnWindowsHome()
		{
			Lib.EditionCanAddPasswords = false;
			KeysCanBeDeleted = true;
			Q.DisableAutoUnlockResult = S.DisableAutoUnlockResult = OperationResults.EditionNotSupported;
			ErrorFrom(() => Read(S).DisableAutoUnlock());
			AssertLog(); // It has no other way in.

			Q.Conversion = ConversionStatus.EncryptionInProgress;
			StringAssert.Contains(ErrorFrom(() => Read(Q).DisableAutoUnlock()), "still encrypting");
			AssertLog();

			Q.Conversion = ConversionStatus.FullyEncrypted;
			Read(Q).DisableAutoUnlock();
			AssertLog("Q: key deleted");
			Assert.AreEqual("", Read(Q).AutoUnlockText);
		}

		[TestMethod]
		public void AutoUnlockStaysOffAfterUnlocking()
		{
			var waiting = new List<Action>();
			Lib.InBackground = waiting.Add;
			KeysCanBeDeleted = true;
			R.AutoUnlock = false;

			R.IsLocked = true;
			Read(R).Unlock(RecoveryKeyOfR);
			Assert.AreEqual(0, waiting.Count, "only Windows Home turns it on again");

			Lib.EditionCanAddPasswords = false;
			Read(R).Unlock(RecoveryKeyOfR);
			Assert.AreEqual(0, waiting.Count, "it was already open");
			Q.IsLocked = true;
			Read(Q).Unlock(RecoveryKeyOfQ);
			Assert.AreEqual(0, waiting.Count, "it has a password in Windows");

			R.IsLocked = true;
			Read(R).Unlock(RecoveryKeyOfR);
			FakeDrive.Log.Clear();
			System.Threading.Tasks.Task.Delay(50).ContinueWith(t => R.AutoUnlock = true);
			waiting.Single()();
			AssertLog("R: key deleted");
			Assert.IsFalse(R.AutoUnlock);

			waiting.Single()(); // Windows doesn't always turn it on.
			AssertLog("R: key deleted");
		}

		[TestMethod]
		public void AutoUnlockIsNotShownWhileItIsBeingTurnedOff()
		{
			Action watch = null;
			Lib.InBackground = action => watch = action;
			Lib.EditionCanAddPasswords = false;
			R.LocksOnlyWithoutAutoUnlock = true;
			void UnlockR()
			{
				R.IsLocked = true;
				Read(R).Unlock(RecoveryKeyOfR);
				R.AutoUnlock = true;
			}

			UnlockR();
			Assert.AreEqual("", Read(R).AutoUnlockText);
			Assert.AreEqual("On", Read(Q).AutoUnlockText, "others aren't affected");
			watch();
			Assert.AreEqual("On", Read(R).AutoUnlockText, "it couldn't be turned off");
			StringAssert.Contains(ErrorFrom(() => Read(R).Lock()), "0x80310097");

			KeysCanBeDeleted = true;
			StringAssert.Contains(ErrorFrom(() => Read(R).Lock()), "0x80310097", "locking shouldn't turn off auto-unlock that someone wants");
			UnlockR();
			Read(R).Lock();
			Assert.IsTrue(R.IsLocked && !R.AutoUnlock, "it can be locked again straight away");
			watch();
			Assert.AreEqual(0, Lib.Watched.Count);
		}

		[TestMethod]
		public void AutoUnlockThatStaysOnIsReported()


		{
			Lib.EditionCanAddPasswords = false;
			Q.DisableAutoUnlockResult = OperationResults.EditionNotSupported;
			StringAssert.Contains(ErrorFrom(() => Read(Q).DisableAutoUnlock()), "will still open by itself");
			AssertLog(); // There was no key to delete.

			KeysCanBeDeleted = Q.KeepsAutoUnlock = true;
			StringAssert.Contains(ErrorFrom(() => Read(Q).DisableAutoUnlock()), "will still open by itself");
			AssertLog("Q: key deleted", "id of Q: restored 2");
			Assert.AreEqual("On", Read(Q).AutoUnlockText);
		}

		[TestMethod]
		public void OnlyRealIDsAreLookedUp()
		{
			Assert.IsNull(AutoUnlockKey.DeleteSaved(null));
			Assert.IsNull(AutoUnlockKey.DeleteSaved(""));
			Assert.IsNull(AutoUnlockKey.DeleteSaved(@"..\Something"));
			Assert.IsNull(AutoUnlockKey.DeleteSaved(Guid.NewGuid().ToString("B")), "not there");
		}

		[TestMethod]
		public void WindowsTurnsOffAutoUnlockWhereItCan()
		{
			KeysCanBeDeleted = true;
			Read(Q).DisableAutoUnlock();
			AssertLog("Q: auto-unlock off");
		}

		[TestMethod]
		public void PasswordsCanBeSetWhereWindowsAllowsIt()
		{
			Assert.IsTrue(Read(R).CanSetPassword);
			Assert.IsFalse(Read(Q).CanSetPassword, "already has one");
			StringAssert.Contains(ErrorFrom(() => Read(R).SetPassword(RecoveryKeyOfQ)), "looks like a recovery key");
			Read(R).SetPassword("new password");
			Assert.AreEqual("Yes", Read(R).HasPasswordText);

			S.SetPassphraseResult = OperationResults.EditionNotSupported;
			StringAssert.Contains(ErrorFrom(() => Read(S).SetPassword("new password")), "This edition of Windows");
		}

		[TestMethod]
		public void ErrorCodesAreDistinct()
		{
			var values = Enum.GetNames(typeof(OperationResults)).Select(n => (uint)Enum.Parse(typeof(OperationResults), n)).ToList();
			CollectionAssert.AllItemsAreUnique(values);
			// 0x80310031 is the code Windows describes as "Only one key protector of this type is allowed".
			Assert.AreEqual(0x80310031u, (uint)OperationResults.FVE_E_PROTECTOR_EXISTS);
		}
	}
}
