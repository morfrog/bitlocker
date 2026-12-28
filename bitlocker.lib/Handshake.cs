using System.IO;
using System.Security.Cryptography;

namespace BitLocker.Lib
{
	/// <summary>
	/// Lets the app show the service that it knows a shared secret, without sending the secret itself.
	/// </summary>
	/// <remarks>
	/// The service makes a new secret each time it starts, in a folder only administrators can change. Any program can read
	/// it, so this only adds to the check on which program is calling. It doesn't replace it.
	/// </remarks>
	internal static class Handshake
	{
		private const int Length = 32;

		private static string SecretFile => Path.Combine(InstalledService.Folder, "handshake.key");

		public static byte[] CreateSecret()
		{
			byte[] secret = CreateChallenge();
			File.WriteAllBytes(SecretFile, secret);
			return secret;
		}

		public static byte[] ReadSecret() => File.ReadAllBytes(SecretFile);

		public static byte[] CreateChallenge()
		{
			byte[] bytes = new byte[Length];
			using (var random = RandomNumberGenerator.Create())
				random.GetBytes(bytes);
			return bytes;
		}

		/// <summary>Answers a challenge. A new one is used for every connection, so an old answer can't be used again.</summary>
		public static byte[] Answer(byte[] secret, byte[] challenge)
		{
			using (var hmac = new HMACSHA256(secret))
				return hmac.ComputeHash(challenge);
		}

		public static bool IsCorrect(byte[] secret, byte[] challenge, byte[] answer) =>
			answer != null && SavedKeys.AreEqual(Answer(secret, challenge), answer);
	}
}
