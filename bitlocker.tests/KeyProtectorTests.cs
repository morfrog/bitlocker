using System.Collections.Generic;
using System.Management;
using BDEWrapper;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bitlocker.Tests
{
	[TestClass]
	public class KeyProtectorTests
	{
		/// <summary>Records the calls that would go to Windows.</summary>
		private class RecordingDrive : EncryptedDrive
		{
			public readonly List<string> Calls = new List<string>();
			public OperationResults Result;

			public override ProtectionStatus ProtectionStatus => ProtectionStatus.ProtectionOn;

			internal override ManagementBaseObject GetMethodInputParameters(string method) =>
				Values("VolumeKeyProtectorID", "NewPassphrase");

			internal override OperationResults ExecuteMethod(string method, ManagementBaseObject input, out ManagementBaseObject output)
			{
				Calls.Add($"{method} {input["VolumeKeyProtectorID"]} {input["NewPassphrase"]}");
				output = Values("NewProtectorID");
				output["NewProtectorID"] = "new id";
				return Result;
			}

			private static ManagementBaseObject Values(params string[] names)
			{
				var values = new ManagementClass();
				foreach (string name in names)
					values.Properties.Add(name, CimType.String, false);
				return values;
			}
		}

		[TestMethod]
		[DataRow(OperationResults.S_OK, "new id")]
		[DataRow(OperationResults.FVE_E_POLICY_PASSPHRASE_TOO_SIMPLE, "old id")]
		public void ChangingAPassphraseNeverSuspendsProtection(OperationResults result, string expectedID)
		{
			var drive = new RecordingDrive { Result = result };
			var protector = new KeyProtector(drive, "old id");
			Assert.AreEqual(result, protector.ChangePassphrase("new pass"));
			CollectionAssert.AreEqual(new[] { "ChangePassphrase old id new pass" }, drive.Calls);
			Assert.AreEqual(expectedID, protector.VolumeKeyProtectorID);
		}
	}
}
