using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BitLocker.Lib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Lib = BitLocker.Lib.Bitlocker;

namespace Bitlocker.Tests
{
	/// <summary>
	/// Replaces the PC's drives with fake ones for each test.
	/// </summary>
	public abstract class TestDrives
	{
		internal const string SharedPassword = "shared pass";
		internal const string OtherPassword = "other p\u00E4ss";
		internal const string RecoveryKeyOfQ = "111111-222222-333333-444444-555555-666666-777777-888888";

		internal const string RecoveryKeyOfR = "888888-777777-666666-555555-444444-333333-222222-111111";

		// Read before any test changes it.
		internal static readonly int DefaultCost;

		// In a static constructor because a field initializer can run late, after a test has changed it.
		static TestDrives()
		{
			DefaultCost = SavedKeys.Cost;
		}

		internal FakeDrive E, F, G, Q, R, S;
		internal bool FailReads;
		internal readonly Dictionary<string, StartupLockState> StartupLocks = new Dictionary<string, StartupLockState>();

		[TestInitialize]
		public void UseFakeDrives()
		{
			var keyOfQ = new Guid("aaaa1111-0000-0000-0000-000000000000");
			E = new FakeDrive("E:") { IsLocked = true, Passphrase = SharedPassword };
			F = new FakeDrive("F:") { IsLocked = true, Passphrase = SharedPassword };
			G = new FakeDrive("G:") { IsLocked = true, Passphrase = OtherPassword };
			// These open by themselves. R has only a recovery key, and S has no other way in.
			Q = new FakeDrive("Q:") { AutoUnlock = true, Passphrase = "q password", RecoveryKeyID = keyOfQ, RecoveryKey = RecoveryKeyOfQ };
			R = new FakeDrive("R:") { AutoUnlock = true, RecoveryKeyID = new Guid("bbbb2222-0000-0000-0000-000000000000"), RecoveryKey = RecoveryKeyOfR };
			S = new FakeDrive("S:") { AutoUnlock = true };
			FailReads = false;
			FakeDrive.Log.Clear();

			const ulong gigabyte = 1UL << 30;
			var sizes = new Dictionary<string, ulong>
			{
				[E.DeviceID] = 500 * gigabyte,
				[F.DeviceID] = 60 * gigabyte,
				[G.DeviceID] = 9 * gigabyte,
				[Q.DeviceID] = 1024 * gigabyte,
				[R.DeviceID] = 60 * gigabyte,
			};
			Lib.ReadDrives = () => FailReads ? throw new UnauthorizedAccessException() : new[] { S, R, Q, G, F, E };
			Lib.ReadSizes = () => sizes;
			Lib.ReadBackups = () => new Dictionary<Guid, DateTime> { [keyOfQ] = new DateTime(2026, 12, 26, 8, 14, 0) };
			Lib.EditionCanAddPasswords = true;
			StartupLocks.Clear();
			Lib.ReadStartupLocks = () => new Dictionary<string, StartupLockState>(StartupLocks);
			Lib.SetStartupLock = (id, on) =>
			{
				if (on)
					StartupLocks[id] = StartupLockState.On;
				else
					StartupLocks.Remove(id);
			};

			ProtectedFolder.Path = Path.Combine(Path.GetTempPath(), "bitlocker.tests " + Guid.NewGuid());
			ProtectedFolder.Security = () => null;
			SavedKeys.Cost = 16;
			SavedKeys.EncryptForThisPC = secret => secret.Reverse().ToArray();
			SavedKeys.DecryptOnThisPC = SavedKeys.EncryptForThisPC;
		}

		[TestCleanup]
		public void DeleteSavedKeys()
		{
			if (Directory.Exists(ProtectedFolder.Path))
				Directory.Delete(ProtectedFolder.Path, true);
		}

		internal static Lib.Drive Read(FakeDrive drive) => Lib.GetDrives().Single(d => d.DeviceID == drive.DeviceID);

		internal static void AssertLog(params string[] expected) => CollectionAssert.AreEqual(expected, FakeDrive.Log);
	}
}
