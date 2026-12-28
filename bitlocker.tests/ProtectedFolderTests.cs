using System.IO;
using System.Xml.Linq;
using BitLocker.Lib;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bitlocker.Tests
{
	/// <summary>
	/// Tests that the app only uses a folder that administrators made.
	/// </summary>
	[TestClass]
	public class ProtectedFolderTests : TestDrives
	{
		[TestCleanup]
		public void DeleteOtherFolders()
		{
			string parent = Path.GetDirectoryName(ProtectedFolder.Path);
			foreach (string folder in Directory.GetDirectories(parent, Path.GetFileName(ProtectedFolder.Path) + "?*"))
				Directory.Delete(folder, true);
		}

		[TestMethod]
		public void AFolderMadeByOthersIsNotUsed()
		{
			ProtectedFolder.Prepare(); // Nothing is there yet.
			ProtectedFolder.Save("saved.xml", new XElement("saved"));
			ProtectedFolder.Prepare();
			Assert.IsTrue(File.Exists(ProtectedFolder.GetFile("saved.xml")), "ours is kept");

			ProtectedFolder.IsTrusted = path => false;
			ProtectedFolder.Prepare();
			Assert.IsFalse(Directory.Exists(ProtectedFolder.Path));
		}

		[TestMethod]
		public void OnlyAdministratorsFoldersAreTrusted()
		{
			Assert.IsTrue(ProtectedFolder.IsOwnedByAdministrators(System.Environment.GetFolderPath(System.Environment.SpecialFolder.CommonApplicationData)));
			Directory.CreateDirectory(ProtectedFolder.Path);
			using (var user = System.Security.Principal.WindowsIdentity.GetCurrent())
			{
				var security = new System.Security.AccessControl.DirectorySecurity();
				security.SetOwner(user.User);
				Directory.SetAccessControl(ProtectedFolder.Path, security);
			}
			Assert.IsFalse(ProtectedFolder.IsOwnedByAdministrators(ProtectedFolder.Path));
		}
	}
}
