using System;

namespace BitLocker.Lib
{
	/// <summary>
	/// A BitLocker operation failed. The message is suitable for showing to the user.
	/// </summary>
	public class BitlockerException : Exception
	{
		public BitlockerException(string message, Exception inner = null) : base(message, inner)
		{
		}
	}
}
