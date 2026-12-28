using System;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Xml.Linq;
using BDEWrapper;
using BitLocker.Lib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Lib = BitLocker.Lib.Bitlocker;

namespace Bitlocker.Tests
{
	[TestClass]
	public class SavedKeysTests : TestDrives
	{
		private const string AppPassword = "p\u00E4ssword for the app";

		private static string ErrorFrom(Action action) => Assert.ThrowsException<BitlockerException>(action).Message;

		private string PathOfQ => SavedKeys.GetPath(Q.RecoveryKeyID.Value);

		[TestInitialize]
		public void UseWindowsHome()
		{
			Lib.EditionCanAddPasswords = false;
			Q.Passphrase = null;
		}

		[TestMethod]
		public void APasswordStandsInForTheRecoveryKey()
		{
			Assert.AreEqual("No", Read(Q).HasPasswordText);
			Read(Q).SetPassword(AppPassword);
			AssertLog();

			Q.IsLocked = true;
			Assert.AreEqual("This app only", Read(Q).HasPasswordText);
			Assert.AreEqual("That password is incorrect.", ErrorFrom(() => Read(Q).Unlock("wrong")));
			StringAssert.EndsWith(ErrorFrom(() => Read(Q).Unlock(RecoveryKeyOfQ.Substring(1))), "but this has 47.");
			AssertLog();
			Read(Q).Unlock(AppPassword);
			AssertLog($"Q: key {RecoveryKeyOfQ}");
			Assert.IsFalse(Q.IsLocked);

			Q.IsLocked = true;
			Read(Q).Unlock(RecoveryKeyOfQ);
			Assert.IsFalse(Q.IsLocked, "the recovery key itself should still work");
		}

		[TestMethod]
		public void ThePasswordCanBeReplaced()
		{
			Read(Q).SetPassword(AppPassword);
			Assert.IsTrue(Read(Q).CanSetPassword);
			Read(Q).SetPassword("another password");
			Assert.AreEqual(1, Directory.GetFiles(ProtectedFolder.Path).Length);
			Q.IsLocked = true;
			ErrorFrom(() => Read(Q).Unlock(AppPassword));
			Read(Q).Unlock("another password");
		}

		[TestMethod]
		public void TheFileHoldsNeitherSecret()
		{
			Read(Q).SetPassword(AppPassword);
			string first = File.ReadAllText(PathOfQ);
			foreach (string secret in new[] { AppPassword, RecoveryKeyOfQ, RecoveryKeyOfQ.Substring(0, 6) })
			{
				Assert.IsFalse(first.Contains(secret));
				Assert.IsFalse(first.Contains(Convert.ToBase64String(Encoding.UTF8.GetBytes(secret)).Substring(0, 6)));
			}
			Read(Q).SetPassword(AppPassword);
			foreach (string name in new[] { "salt", "pcSecret", "iv", "data", "mac" })
				Assert.AreNotEqual((string)XElement.Parse(first).Element(name), (string)XElement.Load(PathOfQ).Element(name), name);
		}

		[TestMethod]
		public void ChangedFilesAreRejected()
		{
			Read(Q).SetPassword(AppPassword);
			Q.IsLocked = true;
			string original = File.ReadAllText(PathOfQ);
			foreach (string name in new[] { "salt", "pcSecret", "iv", "data", "mac" })
			{
				XElement file = XElement.Parse(original);
				byte[] bytes = Convert.FromBase64String((string)file.Element(name));
				bytes[0] ^= 1;
				file.Element(name).Value = Convert.ToBase64String(bytes);
				file.Save(PathOfQ);
				Assert.AreEqual("That password is incorrect.", ErrorFrom(() => Read(Q).Unlock(AppPassword)), name);
			}
			foreach (string contents in new[] { "", "not xml", "<savedKey/>", "<savedKey version='1'><cost>99999999999</cost></savedKey>",
				original.Replace("version=\"1\"", "version=\"2\""), original.Replace("<cost>16<", "<cost>1073741824<"),
				original.Replace("<cost>16<", "<cost>17<") })
			{
				File.WriteAllText(PathOfQ, contents);
				StringAssert.Contains(ErrorFrom(() => Read(Q).Unlock(AppPassword)), "couldn't be read", contents);
			}
			AssertLog();
			Read(Q).Unlock(RecoveryKeyOfQ);
		}

		[TestMethod]
		public void AnotherDrivesFileIsRejected()
		{
			Read(Q).SetPassword(AppPassword);
			File.Copy(PathOfQ, SavedKeys.GetPath(R.RecoveryKeyID.Value));
			R.IsLocked = true;
			ErrorFrom(() => Read(R).Unlock(AppPassword));
			AssertLog();
		}

		[TestMethod]
		public void AReplacedRecoveryKeyIsExplained()
		{
			Read(Q).SetPassword(AppPassword);
			Q.IsLocked = true;
			Q.RecoveryKey = RecoveryKeyOfR;
			StringAssert.Contains(ErrorFrom(() => Read(Q).Unlock(AppPassword)), "no longer opens this drive");

			Q.RecoveryKeyID = Guid.NewGuid();
			Assert.AreEqual("No", Read(Q).HasPasswordText, "the saved key isn't for this one");
		}

		[TestMethod]
		public void OnlyDrivesWithARecoveryKeyCanHaveOne()
		{
			Assert.IsTrue(Read(R).CanSetPassword);
			Assert.IsFalse(Read(S).CanSetPassword);
			Assert.IsFalse(Read(E).CanSetPassword, "locked");
			StringAssert.Contains(ErrorFrom(() => Read(S).SetPassword(AppPassword)), "no recovery key");
			StringAssert.Contains(ErrorFrom(() => Read(R).SetPassword(RecoveryKeyOfQ)), "looks like a recovery key");
		}

		[TestMethod]
		public void NothingIsSavedIfTheRecoveryKeyCannotBeRead()
		{
			Q.RecoveryKey = null;
			StringAssert.Contains(ErrorFrom(() => Read(Q).SetPassword(AppPassword)), "didn't return");
			Q.GetRecoveryKeyResult = OperationResults.FVE_E_LOCKED_VOLUME;
			ErrorFrom(() => Read(Q).SetPassword(AppPassword));
			Assert.AreEqual("No", Read(Q).HasPasswordText);
		}

		[TestMethod]
		public void AFailureToSaveIsReported()
		{
			File.WriteAllText(ProtectedFolder.Path, "a file where the folder should be");
			try
			{
				StringAssert.StartsWith(ErrorFrom(() => Read(Q).SetPassword(AppPassword)), "The password couldn't be saved");
			}
			finally
			{
				File.Delete(ProtectedFolder.Path);
			}
		}

		[TestMethod]
		public void ARealPasswordAlsoWorksAndReplacesIt()
		{
			Read(Q).SetPassword(AppPassword);
			Q.Passphrase = "real password";
			Q.IsLocked = true;
			Assert.AreEqual("Yes", Read(Q).HasPasswordText);
			Read(Q).Unlock("real password");
			Q.IsLocked = true;
			Read(Q).Unlock(AppPassword);

			Lib.EditionCanAddPasswords = true;
			Q.Passphrase = null;
			Read(Q).SetPassword("new real password");
			Assert.IsFalse(File.Exists(PathOfQ), "the old password should stop working");
		}

		[TestMethod]
		public void TheFileOnlyWorksOnThisPC()
		{
			Read(Q).SetPassword(AppPassword);
			Q.IsLocked = true;
			SavedKeys.DecryptOnThisPC = secret => new byte[32];
			Assert.AreEqual("That password is incorrect.", ErrorFrom(() => Read(Q).Unlock(AppPassword)));
			SavedKeys.DecryptOnThisPC = secret => throw new CryptographicException("no such key");
			StringAssert.Contains(ErrorFrom(() => Read(Q).Unlock(AppPassword)), "security chip");
			AssertLog();
		}

		[TestMethod]
		public void NothingIsSavedWithoutASecurityChip()
		{
			SavedKeys.EncryptForThisPC = secret => throw new PlatformNotSupportedException("no chip");
			StringAssert.Contains(ErrorFrom(() => Read(Q).SetPassword(AppPassword)), "wasn't saved");
			Assert.AreEqual("No", Read(Q).HasPasswordText);
		}

		[TestMethod]
		public void TheRealSecurityChipWorks()
		{
			string keyName = "bitlocker.tests " + Guid.NewGuid();
			byte[] secret = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray();
			bool hasChip = true;
			try
			{
				byte[] encrypted;
				try
				{
					encrypted = SecurityChip.Encrypt(secret, keyName);
				}
				catch (Exception ex) when (ex is CryptographicException || ex is PlatformNotSupportedException)
				{
					hasChip = false;
					Assert.Inconclusive("This PC has no usable TPM: " + ex.Message);
					return;
				}
				CollectionAssert.AreEqual(secret, SecurityChip.Decrypt(encrypted, keyName));
				encrypted[0] ^= 1;
				Assert.ThrowsException<CryptographicException>(() => SecurityChip.Decrypt(encrypted, keyName));
				SecurityChip.DeleteKey(keyName);
				Assert.ThrowsException<CryptographicException>(() => SecurityChip.Decrypt(encrypted, keyName));
			}
			finally
			{
				if (hasChip) // Without one, even looking for the key fails.
					SecurityChip.DeleteKey(keyName);
			}
		}

		[TestMethod]
		public void ThePasswordHashIsStandardScrypt()
		{
			Assert.AreEqual(512, 128L * 8 * DefaultCost >> 20, "MB of memory for each guess");
			// From RFC 7914, section 12.
			byte[] actual = Scrypt.DeriveKey(Encoding.ASCII.GetBytes("pleaseletmein"), Encoding.ASCII.GetBytes("SodiumChloride"), 16384, 8, 64);
			Assert.AreEqual("7023BDCB3AFD7348461C06CD81FD38EBFDA8FBBA904F8E3EA9B543F6545DA1F2" +
				"D5432955613F0FCF62D49705242A9AF9E61E85DC0D651E40DFCF017B45575887", BitConverter.ToString(actual).Replace("-", ""));
		}

		[TestMethod]
		public void OnlyAdministratorsAndWindowsCanReadTheFolder()
		{
			DirectorySecurity security = ProtectedFolder.AdministratorsOnly();
			var rules = security.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().ToList();
			CollectionAssert.AreEquivalent(new[] { "S-1-5-32-544", "S-1-5-18" }, rules.Select(r => r.IdentityReference.Value).ToList());
			Assert.IsTrue(security.AreAccessRulesProtected, "shouldn't inherit access for other users");
			Assert.AreEqual("S-1-5-32-544", security.GetOwner(typeof(SecurityIdentifier)).Value);
		}
	}
}
