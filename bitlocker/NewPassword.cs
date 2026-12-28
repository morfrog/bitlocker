using System.Security;

namespace Bitlocker
{
	/// <summary>What the user entered to set a password.</summary>
	internal class NewPassword
	{
		public SecureString Password { get; set; }

		/// <summary>The drive's current password or its recovery key, if that was asked for.</summary>
		public SecureString Proof { get; set; }
	}
}
