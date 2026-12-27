namespace BDEWrapper
{
	/// <summary>
	/// The encryption state of a volume, as returned by GetConversionStatus.
	/// </summary>
	public enum ConversionStatus : uint
	{
		FullyDecrypted = 0,
		FullyEncrypted = 1,
		EncryptionInProgress = 2,
		DecryptionInProgress = 3,
		EncryptionPaused = 4,
		DecryptionPaused = 5,
	}
}
