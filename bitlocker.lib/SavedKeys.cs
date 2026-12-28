using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace BitLocker.Lib
{
	/// <summary>
	/// Keeps recovery keys on this PC, each encrypted with a password, so the password can stand in for the key.
	/// </summary>
	/// <remarks>
	/// The encryption keys need both the password, stretched with scrypt, and a random secret that only this PC's TPM can
	/// decrypt. A copy of the file is therefore useless elsewhere, even to someone who guesses the password.
	/// One key is for AES-256-CBC, and one for an HMAC-SHA256 over everything in the file. Checking the HMAC first detects
	/// both a wrong password and a damaged file.
	/// </remarks>
	internal static class SavedKeys
	{
		private const byte Version = 1;
		private const int SaltLength = 16;
		private const int BlockSize = 8;
		private const int MaxCost = 1 << 20;

		/// <summary>
		/// Makes each guess at a password need 512 MB of memory and about a second. Saved in the file, so raising it doesn't
		/// break older files.
		/// </summary>
		internal static int Cost = 1 << 19;

		// Replaced in tests, which may not have a TPM.
		internal static Func<byte[], byte[]> EncryptForThisPC = SecurityChip.Encrypt;
		internal static Func<byte[], byte[]> DecryptOnThisPC = SecurityChip.Decrypt;

		public static bool Exists(Guid keyID) => File.Exists(GetPath(keyID));

		/// <summary>
		/// Saves a recovery key, replacing any saved before with the same ID.
		/// </summary>
		public static void Save(Guid keyID, string recoveryKey, string password)
		{
			byte[] salt = new byte[SaltLength];
			byte[] pcSecret = new byte[32];
			using (var random = RandomNumberGenerator.Create())
			{
				random.GetBytes(salt);
				random.GetBytes(pcSecret);
			}

			byte[] encryptedSecret;
			try
			{
				encryptedSecret = EncryptForThisPC(pcSecret);
			}
			catch (Exception ex) when (IsChipFailure(ex))
			{
				throw new BitlockerException("The password wasn't saved, because this PC's security chip (TPM) couldn't be used: " +
					ex.Message.Trim(), ex);
			}

			byte[] iv, data, mac;
			DeriveKeys(password, salt, Cost, pcSecret, out byte[] encryptionKey, out byte[] macKey);
			byte[] plain = Encoding.ASCII.GetBytes(recoveryKey);
			try
			{
				using (var aes = new AesCng { Key = encryptionKey })
				using (ICryptoTransform encryptor = aes.CreateEncryptor())
				{
					iv = aes.IV;
					data = encryptor.TransformFinalBlock(plain, 0, plain.Length);
				}
				mac = ComputeMac(macKey, keyID, Cost, salt, encryptedSecret, iv, data);
			}
			finally
			{
				Clear(encryptionKey, macKey, plain, pcSecret);
			}

			var file = new XElement("savedKey",
				new XAttribute("version", Version),
				new XElement("keyID", keyID),
				new XElement("cost", Cost),
				new XElement("salt", Convert.ToBase64String(salt)),
				new XElement("pcSecret", Convert.ToBase64String(encryptedSecret)),
				new XElement("iv", Convert.ToBase64String(iv)),
				new XElement("data", Convert.ToBase64String(data)),
				new XElement("mac", Convert.ToBase64String(mac)));
			try
			{
				ProtectedFolder.Save(GetFileName(keyID), file);
			}
			catch (Exception ex) when (ProtectedFolder.IsFileFailure(ex))
			{
				throw new BitlockerException("The password couldn't be saved: " + ex.Message.Trim(), ex);
			}
		}

		/// <summary>
		/// Returns the recovery key, or null if the password is wrong.
		/// </summary>
		public static string Read(Guid keyID, string password)
		{
			int cost;
			byte[] salt, encryptedSecret, iv, data, mac;
			try
			{
				XElement file = XElement.Load(GetPath(keyID));
				byte[] Bytes(string name) => Convert.FromBase64String((string)file.Element(name) ?? "");
				cost = (int)file.Element("cost");
				salt = Bytes("salt");
				encryptedSecret = Bytes("pcSecret");
				iv = Bytes("iv");
				data = Bytes("data");
				mac = Bytes("mac");
				if ((string)file.Attribute("version") != Version.ToString() || cost < 2 || cost > MaxCost || (cost & (cost - 1)) != 0
					|| salt.Length != SaltLength || iv.Length != 16)
					throw new FormatException("Unexpected contents.");
			}
			catch (Exception ex) when (ProtectedFolder.IsFileFailure(ex) || ex is XmlException || ex is FormatException
				|| ex is OverflowException || ex is ArgumentNullException)
			{
				throw new BitlockerException("The password saved for this drive couldn't be read. Use its 48-digit recovery key.", ex);
			}

			byte[] pcSecret;
			try
			{
				pcSecret = DecryptOnThisPC(encryptedSecret);
			}
			catch (Exception ex) when (IsChipFailure(ex))
			{
				throw new BitlockerException("This PC's security chip (TPM) couldn't open the password saved for this drive. " +
					"Use its 48-digit recovery key, then set the password again.", ex);
			}

			DeriveKeys(password, salt, cost, pcSecret, out byte[] encryptionKey, out byte[] macKey);
			byte[] plain = null;
			try
			{
				if (!AreEqual(mac, ComputeMac(macKey, keyID, cost, salt, encryptedSecret, iv, data)))
					return null;
				using (var aes = new AesCng { Key = encryptionKey, IV = iv })
				using (ICryptoTransform decryptor = aes.CreateDecryptor())
					plain = decryptor.TransformFinalBlock(data, 0, data.Length);
				return Encoding.ASCII.GetString(plain);
			}
			finally
			{
				Clear(encryptionKey, macKey, plain, pcSecret);
			}
		}

		public static void Delete(Guid keyID)
		{
			try
			{
				if (Exists(keyID))
					File.Delete(GetPath(keyID));
			}
			catch (Exception ex) when (ProtectedFolder.IsFileFailure(ex))
			{
				throw new BitlockerException("The old password for this app couldn't be deleted: " + ex.Message.Trim(), ex);
			}
		}

		internal static string GetPath(Guid keyID) => ProtectedFolder.GetFile(GetFileName(keyID));

		private static string GetFileName(Guid keyID) => keyID.ToString("D").ToUpperInvariant() + ".xml";

		private static bool IsChipFailure(Exception ex) => ex is CryptographicException || ex is PlatformNotSupportedException;

		private static byte[] ComputeMac(byte[] key, Guid keyID, int cost, byte[] salt, byte[] encryptedSecret, byte[] iv, byte[] data)
		{
			// Everything before the data has a fixed or stated length, so two different files can't give the same bytes.
			byte[] content = new byte[] { Version }.Concat(keyID.ToByteArray()).Concat(BitConverter.GetBytes(cost)).Concat(salt)
				.Concat(BitConverter.GetBytes(encryptedSecret.Length)).Concat(encryptedSecret).Concat(iv).Concat(data).ToArray();
			using (var hmac = new HMACSHA256(key))
				return hmac.ComputeHash(content);
		}

		internal static bool AreEqual(byte[] a, byte[] b)
		{
			int difference = a.Length ^ b.Length;
			for (int i = 0; i < a.Length && i < b.Length; i++)
				difference |= a[i] ^ b[i];
			return difference == 0;
		}

		private static void DeriveKeys(string password, byte[] salt, int cost, byte[] pcSecret, out byte[] encryptionKey, out byte[] macKey)
		{
			byte[] secret = Encoding.UTF8.GetBytes(password);
			byte[] stretched = null, derived = null;
			try
			{
				stretched = Scrypt.DeriveKey(secret, salt, cost, BlockSize, 64);
				using (var hmac = new HMACSHA512(pcSecret))
					derived = hmac.ComputeHash(stretched);
				encryptionKey = derived.Take(32).ToArray();
				macKey = derived.Skip(32).ToArray();
			}
			catch (OutOfMemoryException ex)
			{
				throw new BitlockerException("There isn't enough free memory to check the password. Close some programs and try again.", ex);
			}
			finally
			{
				Clear(secret, stretched, derived);
			}
		}

		private static void Clear(params byte[][] secrets)
		{
			foreach (byte[] secret in secrets)
			{
				if (secret != null)
					Array.Clear(secret, 0, secret.Length);
			}
		}
	}
}
