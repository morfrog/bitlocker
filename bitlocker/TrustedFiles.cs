using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

#if SERVICE
namespace BitlockerService
#else
namespace Bitlocker
#endif
{
	/// <summary>
	/// Refuses to run with files that aren't signed by whoever signed this program. Does nothing in an unsigned build.
	/// </summary>
	/// <remarks>
	/// This is compiled into both programs rather than shared in a library, because it has to run before any library is
	/// loaded. It is a second line of defence: installing to Program Files is what stops other programs changing the files.
	/// </remarks>
	internal static class TrustedFiles
	{
		private const uint Valid = 0;
		// The signature matches the file, but Windows doesn't trust the certificate, as with one made for testing.
		private const uint UntrustedRoot = 0x800B0109;
		private const uint Expired = 0x800B0101;

		/// <summary>Checks the libraries beside this program. Throws SecurityException if one can't be trusted.</summary>
		public static void Check()
		{
			string program = Assembly.GetExecutingAssembly().Location;
			if (GetSigner(program) == null)
				return;

			foreach (string library in Directory.GetFiles(Path.GetDirectoryName(program), "*.dll"))
			{
				if (!HasSameSigner(library, program))
					throw new System.Security.SecurityException($"{Path.GetFileName(library)} isn't signed by the publisher of this app. Install the app again.");
			}

			// Anything loaded later has to come from here or from .NET itself.
			string folder = Path.GetDirectoryName(program) + "\\";
			AppDomain.CurrentDomain.AssemblyLoad += (sender, e) =>
			{
				Assembly loaded = e.LoadedAssembly;
				if (!loaded.IsDynamic && !loaded.GlobalAssemblyCache && !IsInRuntime(loaded.Location)
					&& !(loaded.Location.StartsWith(folder, StringComparison.OrdinalIgnoreCase) && HasSameSigner(loaded.Location, program)))
					Environment.FailFast("An unexpected library was loaded: " + loaded.FullName);
			};
		}

		/// <summary>Whether both files are intact and signed with the same certificate.</summary>
		public static bool HasSameSigner(string file, string program)
		{
			string signer = GetSigner(program);
			uint status = Verify(program);
			return signer != null && (status == Valid || status == UntrustedRoot || status == Expired)
				&& GetSigner(file) == signer && Verify(file) == status;
		}

		public static bool IsSigned(string file) => GetSigner(file) != null;

		private static bool IsInRuntime(string path) =>
			path.StartsWith(RuntimeEnvironment.GetRuntimeDirectory(), StringComparison.OrdinalIgnoreCase);

		private static string GetSigner(string file)
		{
			try
			{
				using (var certificate = new X509Certificate2(X509Certificate.CreateFromSignedFile(file)))
				using (var sha = SHA256.Create())
					return BitConverter.ToString(sha.ComputeHash(certificate.RawData));
			}
			catch (CryptographicException)
			{
				return null; // Not signed.
			}
		}

		/// <summary>Asks Windows whether the signature matches the file and its certificate is trusted.</summary>
		private static uint Verify(string file)
		{
			var fileInfo = new WINTRUST_FILE_INFO { Size = Marshal.SizeOf(typeof(WINTRUST_FILE_INFO)), Path = file };
			IntPtr filePointer = Marshal.AllocHGlobal(fileInfo.Size);
			try
			{
				Marshal.StructureToPtr(fileInfo, filePointer, false);
				var data = new WINTRUST_DATA
				{
					Size = Marshal.SizeOf(typeof(WINTRUST_DATA)),
					UIChoice = 2, // None
					UnionChoice = 1, // File
					File = filePointer,
					ProviderFlags = 0x1000, // Only use what's cached: there may be no network when Windows starts.
				};
				var action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE"); // WINTRUST_ACTION_GENERIC_VERIFY_V2
				return WinVerifyTrust(new IntPtr(-1), ref action, ref data);
			}
			finally
			{
				Marshal.DestroyStructure(filePointer, typeof(WINTRUST_FILE_INFO));
				Marshal.FreeHGlobal(filePointer);
			}
		}

		[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
		private struct WINTRUST_FILE_INFO
		{
			public int Size;
			[MarshalAs(UnmanagedType.LPWStr)] public string Path;
			public IntPtr File;
			public IntPtr KnownSubject;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct WINTRUST_DATA
		{
			public int Size;
			public IntPtr PolicyCallbackData;
			public IntPtr SIPClientData;
			public int UIChoice;
			public int RevocationChecks;
			public int UnionChoice;
			public IntPtr File;
			public int StateAction;
			public IntPtr StateData;
			public IntPtr URLReference;
			public int ProviderFlags;
			public int UIContext;
			public IntPtr SignatureSettings;
		}

		[DllImport("wintrust.dll")]
		[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
		private static extern uint WinVerifyTrust(IntPtr window, ref Guid action, ref WINTRUST_DATA data);
	}
}
