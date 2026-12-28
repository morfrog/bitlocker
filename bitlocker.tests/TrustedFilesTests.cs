using System;
using System.IO;
using System.Management.Automation;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using BitlockerService;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bitlocker.Tests
{
	[TestClass]
	public class TrustedFilesTests
	{
		private string _folder;

		[TestInitialize]
		public void CreateFolder() => Directory.CreateDirectory(_folder = Path.Combine(Path.GetTempPath(), "bitlocker.tests " + Guid.NewGuid()));

		[TestCleanup]
		public void DeleteFolder() => Directory.Delete(_folder, true);

		/// <summary>Makes a certificate for this test only. It is never added to Windows, so nothing else trusts it.</summary>
		private static X509Certificate2 CreateCertificate()
		{
			using (RSA key = RSA.Create())
			{
				key.KeySize = 2048;
				var request = new CertificateRequest("CN=Test", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
				request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { new Oid("1.3.6.1.5.5.7.3.3") }, true));
				using (X509Certificate2 certificate = request.CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(1)))
					return new X509Certificate2(certificate.Export(X509ContentType.Pfx, "test"), "test", X509KeyStorageFlags.Exportable);
			}
		}

		private string Copy(string name, X509Certificate2 certificate = null)
		{
			string path = Path.Combine(_folder, name);
			File.Copy(typeof(BDEWrapper.EncryptedDrive).Assembly.Location, path);
			if (certificate != null)
				Sign(path, certificate);
			return path;
		}

		/// <summary>Uses the same command as the build script.</summary>
		private static void Sign(string path, X509Certificate2 certificate)
		{
			using (PowerShell shell = PowerShell.Create())
			{
				var result = (Signature)shell.AddCommand("Set-AuthenticodeSignature").AddParameter("FilePath", path)
					.AddParameter("Certificate", certificate).AddParameter("HashAlgorithm", "SHA256").Invoke()[0].BaseObject;
				Assert.IsNotNull(result.SignerCertificate, result.StatusMessage);
			}
		}

		[TestMethod]
		public void FilesMustHaveTheSameSigner()
		{
			using (X509Certificate2 ours = CreateCertificate())
			using (X509Certificate2 other = CreateCertificate())
			{
				string program = Copy("program.exe", ours);
				string library = Copy("library.dll", ours);
				Assert.IsTrue(TrustedFiles.IsSigned(program));
				Assert.IsTrue(TrustedFiles.HasSameSigner(library, program));

				// The same name on the certificate isn't enough.
				Assert.IsFalse(TrustedFiles.HasSameSigner(Copy("other.dll", other), program));
				string unsigned = Copy("unsigned.dll");
				Assert.IsFalse(TrustedFiles.IsSigned(unsigned));
				Assert.IsFalse(TrustedFiles.HasSameSigner(unsigned, program));
				Assert.IsFalse(TrustedFiles.HasSameSigner(unsigned, unsigned), "two unsigned files don't match");

				byte[] contents = File.ReadAllBytes(library);
				contents[contents.Length / 3] ^= 1;
				File.WriteAllBytes(library, contents);
				Assert.IsTrue(TrustedFiles.IsSigned(library));
				Assert.IsFalse(TrustedFiles.HasSameSigner(library, program), "changed after it was signed");
			}
		}
	}
}
