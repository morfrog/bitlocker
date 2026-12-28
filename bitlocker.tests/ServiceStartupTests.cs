using System;
using System.Collections.Generic;
using System.IO;
using BitLocker.Lib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Lib = BitLocker.Lib.Bitlocker;

namespace Bitlocker.Tests
{
	/// <summary>
	/// Tests locking drives at startup, which the service or a standalone app does.
	/// </summary>
	[TestClass]
	public class ServiceStartupTests : TestDrives
	{
		[TestInitialize]
		public void UseTheRealList()
		{
			Lib.ReadStartupLocks = StartupLock.GetAll;
			Lib.SetStartupLock = StartupLock.Set;
		}

		/// <summary>Runs it as Windows starts, doing something after each attempt. Returns how many attempts followed the first.</summary>
		private static int LockAll(bool waitForWindows, Action<int> afterAttempt = null)
		{
			int pauses = 0;
			StartupLock.LockAll(waitForWindows, () =>
			{
				pauses++;
				afterAttempt?.Invoke(pauses);
			});
			return pauses;
		}

		[TestMethod]
		public void ChoicesAreSaved()
		{
			Assert.AreEqual(0, StartupLock.GetAll().Count);
			StartupLock.Set(Q.DeviceID, true);
			StartupLock.Set(Q.DeviceID, true);
			StartupLock.Set(R.DeviceID, true);
			Assert.AreEqual(2, StartupLock.GetAll().Count);
			Assert.IsTrue(Read(Q).LocksAtStartup);
			Assert.IsTrue(Read(R).LocksAtStartup);
			StartupLock.Set(R.DeviceID, false);
			Assert.IsTrue(Read(Q).LocksAtStartup);
			Assert.IsFalse(Read(R).LocksAtStartup);
		}

		[TestMethod]
		public void OnlyChosenDrivesAreLocked()
		{
			StartupLock.Set(Q.DeviceID, true);
			Assert.AreEqual(0, LockAll(true), "stops once it's done");
			AssertLog("Q: lock");
			Assert.IsFalse(R.IsLocked || S.IsLocked);
		}

		[TestMethod]
		public void AListSwitchedOffInAnEarlierVersionStaysOff()
		{
			StartupLock.Set(Q.DeviceID, true);
			string path = ProtectedFolder.GetFile("startup.xml");
			string saved = File.ReadAllText(path);
			File.WriteAllText(path, saved.Replace("<startup", "<startup on=\"false\""));
			LockAll(true);
			AssertLog();
			StartupLock.Set(R.DeviceID, true);
			Assert.IsTrue(Read(R).LocksAtStartup && !Read(Q).LocksAtStartup);

			File.WriteAllText(path, saved.Replace("<startup", "<startup on=\"true\""));
			LockAll(true);
			AssertLog("Q: lock");
		}

		[TestMethod]
		public void WaitsForWindowsToOpenTheDrive()
		{
			StartupLock.Set(Q.DeviceID, true);
			Q.IsLocked = true;
			LockAll(true, attempt => Q.IsLocked = attempt != 3 && Q.IsLocked);
			AssertLog("Q: lock");
		}

		[TestMethod]
		public void WaitsForWindowsToFindTheDrives()
		{
			StartupLock.Set(Q.DeviceID, true);
			FailReads = true;
			LockAll(true, attempt => FailReads = attempt < 2);
			AssertLog("Q: lock");
		}

		[TestMethod]
		public void SigningInDoesNotLockADriveTheUserHasOpened()
		{
			StartupLock.Set(Q.DeviceID, true);
			Q.IsLocked = true;
			LockAll(false, attempt => Q.IsLocked = false);
			AssertLog();
		}

		[TestMethod]
		public void ADriveInUseIsReportedUntilItLocks()
		{
			StartupLock.Set(Q.DeviceID, true);
			Q.InUse = true;
			Assert.AreEqual(9, LockAll(true));
			Assert.IsTrue(Read(Q).StartupLockFailed);

			LockAll(true, attempt => Q.InUse = attempt < 2);
			Assert.IsTrue(Q.IsLocked);
			Q.IsLocked = false;
			Assert.IsFalse(Read(Q).StartupLockFailed);
		}

		[TestMethod]
		public void ADamagedListIsReported()
		{
			StartupLock.Set(Q.DeviceID, true);
			File.WriteAllText(ProtectedFolder.GetFile("startup.xml"), "<startup");
			Assert.ThrowsException<BitlockerException>(() => LockAll(true));
			AssertLog();
		}
	}
}
