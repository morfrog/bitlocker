using System;
using System.Security.Cryptography;

namespace BitLocker.Lib
{
	/// <summary>
	/// Encrypts small secrets with a key that never leaves this PC's security chip (TPM), so they can't be decrypted
	/// anywhere else. The key belongs to the Windows account that runs the app.
	/// </summary>
	internal static class SecurityChip
	{
		// Named before the app was renamed. Changing it would lose saved passwords, as the key can't be moved.
		private const string KeyName = "BitLocker drives";
		private static readonly CngProvider Provider = new CngProvider("Microsoft Platform Crypto Provider");

		public static byte[] Encrypt(byte[] secret) => Encrypt(secret, KeyName);

		public static byte[] Decrypt(byte[] encrypted) => Decrypt(encrypted, KeyName);

		public static void DeleteKey() => DeleteKey(KeyName);

		internal static byte[] Encrypt(byte[] secret, string keyName)
		{
			using (CngKey key = CngKey.Exists(keyName, Provider) ? CngKey.Open(keyName, Provider) : CreateKey(keyName))
			using (var rsa = new RSACng(key))
				return rsa.Encrypt(secret, RSAEncryptionPadding.OaepSHA256);
		}

		internal static byte[] Decrypt(byte[] encrypted, string keyName)
		{
			using (CngKey key = CngKey.Open(keyName, Provider))
			using (var rsa = new RSACng(key))
				return rsa.Decrypt(encrypted, RSAEncryptionPadding.OaepSHA256);
		}

		internal static void DeleteKey(string keyName)
		{
			if (CngKey.Exists(keyName, Provider))
			{
				using (CngKey key = CngKey.Open(keyName, Provider))
					key.Delete();
			}
		}

		private static CngKey CreateKey(string keyName)
		{
			var parameters = new CngKeyCreationParameters { Provider = Provider, ExportPolicy = CngExportPolicies.None };
			parameters.Parameters.Add(new CngProperty("Length", BitConverter.GetBytes(2048), CngPropertyOptions.None));
			return CngKey.Create(CngAlgorithm.Rsa, keyName, parameters);
		}
	}
}
