using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using BitLocker.Lib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Win32;

namespace Bitlocker.Tests
{
	[TestClass]
	public class AutostartTests
	{
		private const string Program = @"C:\Program Files\BitLocker Manager\Bitlocker.exe";
		private readonly string _key = @"Software\bitlocker.tests " + Guid.NewGuid();
		private readonly string _runKey = Autostart.RunKey;
		private readonly string _approvedKey = Autostart.ApprovedKey;

		// So that this doesn't change what the PC runs.
		[TestInitialize]
		public void UseOwnKeys()
		{
			Autostart.RunKey = _key + @"\Run";
			Autostart.ApprovedKey = _key + @"\Approved";
		}

		[TestCleanup]
		public void DeleteKeys()
		{
			Registry.CurrentUser.DeleteSubKeyTree(_key, throwOnMissingSubKey: false);
			Autostart.RunKey = _runKey;
			Autostart.ApprovedKey = _approvedKey;
		}

		private static string Command()
		{
			using (RegistryKey run = Registry.CurrentUser.OpenSubKey(Autostart.RunKey))
				return run?.GetValue("BitLocker Manager") as string;
		}

		[TestMethod]
		public void TheChoiceIsSaved()
		{
			var autostart = new Autostart(Program, standalone: false, useTask: false);
			Assert.IsFalse(autostart.IsOn || autostart.IsMinimised || autostart.AsksForRights);
			autostart.Set(true, true);
			Assert.IsTrue(autostart.IsOn && autostart.IsMinimised);
			Assert.AreEqual($"\"{Program}\" /startup /minimised", Command());
			autostart.Set(true, false);
			Assert.IsTrue(autostart.IsOn && !autostart.IsMinimised);
			autostart.Set(false, false);
			Assert.IsFalse(autostart.IsOn);
			Assert.IsNull(Command());
			autostart.Set(false, false);
			Assert.IsTrue(new Autostart(Program, standalone: true, useTask: false).AsksForRights);
		}

		[TestMethod]
		public void SwitchingItOffInWindowsCounts()
		{
			var autostart = new Autostart(Program, standalone: false, useTask: false);
			autostart.Set(true, true);
			using (RegistryKey approved = Registry.CurrentUser.CreateSubKey(Autostart.ApprovedKey))
			{
				approved.SetValue("BitLocker Manager", new byte[] { 3, 0, 0, 0 });
				Assert.IsFalse(autostart.IsOn || autostart.IsMinimised);
				approved.SetValue("BitLocker Manager", new byte[] { 2, 0, 0, 0 });
				Assert.IsTrue(autostart.IsOn);
				approved.SetValue("BitLocker Manager", new byte[] { 3, 0, 0, 0 });
				autostart.Set(true, false);
				Assert.IsTrue(autostart.IsOn, "turning it on here should work too");
			}
		}

		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void UninstallingCleansUp(bool deletePasswords)
		{
			string folder = ProtectedFolder.Path;
			Action removeTasks = Cleanup.RemoveTasks, deleteChipKey = Cleanup.DeleteChipKey;
			int tasks = 0, keys = 0;
			try
			{
				ProtectedFolder.Path = Path.Combine(Path.GetTempPath(), "bitlocker.tests " + Guid.NewGuid());
				Directory.CreateDirectory(ProtectedFolder.Path);
				File.WriteAllText(ProtectedFolder.GetFile("saved.xml"), "");
				Cleanup.RemoveTasks = () =>
				{
					tasks++;
					throw new BitlockerException("shouldn't stop the rest");
				};
				Cleanup.DeleteChipKey = () => keys++;

				new Autostart(@"D:\another copy\Bitlocker.exe", standalone: false, useTask: false).Set(true, true);
				Cleanup.Run(Program, deletePasswords);
				Assert.IsNotNull(Command(), "that copy isn't being removed");
				new Autostart(Program, standalone: false, useTask: false).Set(true, true);
				Cleanup.Run(Program, deletePasswords);
				Assert.IsNull(Command());
				Assert.AreEqual(2, tasks);
				Assert.AreEqual(deletePasswords ? 2 : 0, keys);
				Assert.AreEqual(!deletePasswords, Directory.Exists(ProtectedFolder.Path));
			}
			finally
			{
				if (Directory.Exists(ProtectedFolder.Path))
					Directory.Delete(ProtectedFolder.Path, true);
				ProtectedFolder.Path = folder;
				Cleanup.RemoveTasks = removeTasks;
				Cleanup.DeleteChipKey = deleteChipKey;
			}
		}

		[TestMethod]
		public void WindowsAcceptsTheTask()
		{
			StartupTask.Validate(Program, "/startup /minimised"); // Doesn't create it.
			XElement task = XElement.Parse(StartupTask.Create(Program, "/startup /minimised"));
			string Value(string name) => task.Descendants().Single(e => e.Name.LocalName == name).Value;
			Assert.AreEqual($"\"{Program}\"", Value("Command"));
			Assert.AreEqual("/startup /minimised", Value("Arguments"));
			Assert.AreEqual("HighestAvailable", Value("RunLevel"));
			Assert.AreEqual("PT0S", Value("ExecutionTimeLimit"), "Windows would otherwise close the app after 3 days");
		}
	}
}
