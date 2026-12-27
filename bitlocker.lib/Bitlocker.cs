using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using BDEWrapper;

namespace BitLocker.Lib
{
	public class Bitlocker
	{
		/// <summary>
		/// A drive's state at the time it was read. Call GetDrives again to refresh it.
		/// </summary>
		public class Drive
		{
			private readonly EncryptedDrive _drive;

			internal Drive(EncryptedDrive drive, IDictionary<string, ulong> sizes)
			{
				_drive = drive;
				DeviceID = drive.DeviceID;
				Name = drive.DriveLetter ?? "(no letter)";
				Size = sizes.TryGetValue(DeviceID, out ulong size) ? size : (ulong?)null;

				try
				{
					Locked = drive.LockStatus == LockedStatus.Locked;
					Status = Locked ? "Locked" : DescribeUnlocked(drive);
					CanLock = !Locked
						&& !IsSystemDrive(drive.DriveLetter)
						&& drive.ProtectionStatus == ProtectionStatus.ProtectionOn;
				}
				catch (Exception ex) when (ex is ArgumentException || IsWmiFailure(ex))
				{
					// One unreadable drive should not hide the others.
					Status = "Unknown";
				}
			}

			public string DeviceID { get; }

			public string Name { get; }

			/// <summary>Size in bytes, or null if it could not be found.</summary>
			public ulong? Size { get; }

			public string SizeText => Size.HasValue ? FormatSize(Size.Value) : "";

			public string Status { get; }

			public bool Locked { get; }

			public bool CanLock { get; }

			/// <summary>
			/// Unlocks the drive with either its password or its 48-digit recovery key.
			/// </summary>
			public void Unlock(string passwordOrRecoveryKey)
			{
				string recoveryKey = NormalizeRecoveryKey(passwordOrRecoveryKey);
				OperationResults result = Invoke(() => recoveryKey != null
					? _drive.UnlockWithNumericalPassword(recoveryKey)
					: _drive.UnlockWithPassphrase(passwordOrRecoveryKey));

				switch (result)
				{
					case OperationResults.S_OK:
						return;
					case OperationResults.FVE_E_FAILED_AUTHENTICATION:
						throw new BitlockerException(recoveryKey != null
							? "That recovery key doesn't match this drive."
							: "That password is incorrect.");
					case OperationResults.FVE_E_PROTECTOR_NOT_FOUND:
						throw new BitlockerException(recoveryKey != null
							? "This drive doesn't have a recovery key."
							: "This drive doesn't have a password. Try its 48-digit recovery key.");
					default:
						throw new BitlockerException(DescribeError(result));
				}
			}

			/// <summary>
			/// Locks the drive. Fails if any files on it are open.
			/// </summary>
			public void Lock()
			{
				OperationResults result = Invoke(() => _drive.Lock(false));
				if (result == OperationResults.E_ACCESSDENIED)
					throw new BitlockerException("The drive is in use. Close any files or windows open on it and try again.");
				if (result != OperationResults.S_OK)
					throw new BitlockerException(DescribeError(result));
			}
		}

		/// <summary>
		/// Reads the current state of every drive BitLocker can manage. Requires administrator rights.
		/// </summary>
		public static List<Drive> GetDrives()
		{
			return Invoke(() =>
			{
				IDictionary<string, ulong> sizes = GetVolumeSizes();
				return new EncryptedDrives().Drives
					.Select(d => new Drive(d, sizes))
					.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
					.ToList();
			});
		}

		/// <summary>
		/// Returns the recovery key as eight hyphenated groups, or null if the text isn't a recovery key.
		/// </summary>
		internal static string NormalizeRecoveryKey(string text)
		{
			string trimmed = text.Trim();
			if (!Regex.IsMatch(trimmed, @"\A[0-9]{6}([- ]?[0-9]{6}){7}\z"))
				return null;

			string digits = Regex.Replace(trimmed, "[- ]", "");
			return string.Join("-", Enumerable.Range(0, 8).Select(i => digits.Substring(i * 6, 6)));
		}

		internal static string FormatSize(ulong bytes)
		{
			string[] units = { "bytes", "KB", "MB", "GB", "TB", "PB" };
			double value = bytes;
			int unit = 0;
			while (value >= 1024 && unit < units.Length - 1)
			{
				value /= 1024;
				unit++;
			}
			return value.ToString(value < 10 && unit > 0 ? "0.0" : "0") + " " + units[unit];
		}

		private static string DescribeUnlocked(EncryptedDrive drive)
		{
			if (drive.GetConversionStatus(out ConversionStatus status) != OperationResults.S_OK)
				return "Unknown";

			switch (status)
			{
				case ConversionStatus.FullyDecrypted: return "Not encrypted";
				case ConversionStatus.EncryptionInProgress: return "Encrypting";
				case ConversionStatus.DecryptionInProgress: return "Decrypting";
				case ConversionStatus.EncryptionPaused: return "Encryption paused";
				case ConversionStatus.DecryptionPaused: return "Decryption paused";
				case ConversionStatus.FullyEncrypted:
					return drive.ProtectionStatus == ProtectionStatus.ProtectionOn
						? "Unlocked"
						: "Unlocked (protection off)";
				default: return "Unknown";
			}
		}

		private static bool IsSystemDrive(string driveLetter)
		{
			string system = Path.GetPathRoot(Environment.SystemDirectory).TrimEnd('\\');
			return string.Equals(driveLetter, system, StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>
		/// Maps volume IDs to partition sizes, which don't depend on the file system being readable.
		/// </summary>
		private static IDictionary<string, ulong> GetVolumeSizes()
		{
			var sizes = new Dictionary<string, ulong>(StringComparer.OrdinalIgnoreCase);
			try
			{
				using (var search = new ManagementObjectSearcher(
					@"root\Microsoft\Windows\Storage", "SELECT * FROM MSFT_Partition"))
				using (ManagementObjectCollection partitions = search.Get())
				{
					foreach (ManagementBaseObject partition in partitions)
					{
						foreach (string path in (string[])partition["AccessPaths"] ?? new string[0])
							sizes[path] = (ulong)partition["Size"];
					}
				}
			}
			catch (Exception ex) when (IsWmiFailure(ex))
			{
				// Sizes are only informational, so carry on without them.
			}
			return sizes;
		}

		private static bool IsWmiFailure(Exception ex)
		{
			return ex is ManagementException || ex is COMException || ex is UnauthorizedAccessException;
		}

		private static T Invoke<T>(Func<T> action)
		{
			try
			{
				return action();
			}
			catch (Exception ex) when (IsWmiFailure(ex))
			{
				ManagementStatus? code = (ex as ManagementException)?.ErrorCode;
				if (ex is UnauthorizedAccessException || code == ManagementStatus.AccessDenied)
					throw new BitlockerException("Administrator rights are needed to manage BitLocker drives.", ex);
				if (code == ManagementStatus.InvalidNamespace || code == ManagementStatus.InvalidClass)
					throw new BitlockerException("BitLocker isn't available on this PC.", ex);
				if (code == ManagementStatus.NotFound)
					throw new BitlockerException("The drive is no longer connected.", ex);
				throw new BitlockerException("Windows couldn't complete the request: " + ex.Message.Trim(), ex);
			}
		}

		private static string DescribeError(OperationResults result)
		{
			return $"{new Win32Exception(unchecked((int)result)).Message} (0x{(uint)result:X8})";
		}
	}
}
