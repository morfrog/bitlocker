using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using BDEWrapper;
using Microsoft.Win32;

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

			internal Drive(EncryptedDrive drive, IDictionary<string, ulong> sizes, IDictionary<Guid, DateTime> backups)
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

					// This can't be read for locked drives or the Windows drive, so it stays off for those.
					if (!Locked && drive.IsAutoUnlockEnabled(out bool autoUnlock) == OperationResults.S_OK)
						AutoUnlock = autoUnlock;

					// Unlike the above, these can also be read while the drive is locked.
					ILookup<KeyProtectorType, string> protectors = drive.KeyProtectors.ToLookup(k => k.Type, k => k.VolumeKeyProtectorID);
					HasPassword = protectors.Contains(KeyProtectorType.Passphrase);
					HasPasswordText = DescribeHasPassword(protectors.Select(p => p.Key).ToList());

					// Any one recovery key opens the drive, so prefer one that is known to be backed up.
					List<Guid> keys = protectors[KeyProtectorType.NumericalPassword].Select(Guid.Parse).ToList();
					if (keys.Count > 0)
					{
						Guid key = keys.FirstOrDefault(backups.ContainsKey);
						if (key == Guid.Empty)
							key = keys[0];
						RecoveryKeyID = key.ToString().Substring(0, 8).ToUpperInvariant();
						RecoveryKeyBackedUp = backups.TryGetValue(key, out DateTime time) ? time : (DateTime?)null;
					}
				}
				catch (Exception ex) when (ex is ArgumentException || IsWmiFailure(ex))
				{
					// One unreadable drive should not hide the others.
					Status = Status ?? "Unknown";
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

			/// <summary>Whether Windows unlocks this drive by itself. Always false while the drive is locked.</summary>
			public bool AutoUnlock { get; }

			public string AutoUnlockText => AutoUnlock ? "On" : "";

			public bool HasPassword { get; }

			/// <summary>Yes or No, or blank if the drive isn't encrypted or this could not be read.</summary>
			public string HasPasswordText { get; }

			public bool HasRecoveryKey => RecoveryKeyID != null;

			/// <summary>The first part of the recovery key's ID, which is how Microsoft accounts list it. Not secret.</summary>
			public string RecoveryKeyID { get; }

			/// <summary>
			/// When Windows last logged saving the recovery key to a Microsoft account, or null if there is no record.
			/// The log is limited in size and doesn't show whether the key has since been removed from the account.
			/// </summary>
			public DateTime? RecoveryKeyBackedUp { get; }

			public bool CanSetPassword => CanLock && !HasPassword && EditionCanAddPasswords;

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
			/// Gives the drive a password. Any recovery key it has keeps working.
			/// </summary>
			public void SetPassword(string password)
			{
				// Unlock would mistake a password like this for a recovery key.
				if (NormalizeRecoveryKey(password) != null)
					throw new BitlockerException("That looks like a recovery key. Choose a different password.");

				OperationResults result = Invoke(() => _drive.ProtectKeyWithPassphrase(password, out _));
				if (result == OperationResults.EditionNotSupported)
					throw new BitlockerException("This edition of Windows can't add passwords to drives. Windows Pro can.");
				if (result != OperationResults.S_OK)
					throw new BitlockerException(DescribeError(result));
			}

			/// <summary>
			/// Stops Windows unlocking the drive by itself. It stays open until it is next locked or Windows restarts.
			/// </summary>
			public void DisableAutoUnlock()
			{
				if (!HasPassword && !HasRecoveryKey)
					throw new BitlockerException("This drive has no password or recovery key, so auto-unlock is the only way to open it." +
						(CanSetPassword ? " Set a password first." : ""));

				OperationResults result = Invoke(() => _drive.DisableAutoUnlock());
				if (result != OperationResults.S_OK)
					throw new BitlockerException(DescribeError(result));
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
		/// Whether this edition of Windows can add a password to a drive. Windows Home can only unlock with one
		/// that was added elsewhere. Its edition IDs all start with Core.
		/// </summary>
		public static bool EditionCanAddPasswords { get; internal set; } =
			(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "EditionID", null) as string)
				?.StartsWith("Core", StringComparison.OrdinalIgnoreCase) != true;

		// Where the drives' details come from. Replaced in tests.
		internal static Func<IEnumerable<EncryptedDrive>> ReadDrives = () => new EncryptedDrives().Drives;
		internal static Func<IDictionary<string, ulong>> ReadSizes = GetVolumeSizes;
		internal static Func<IDictionary<Guid, DateTime>> ReadBackups = GetAccountBackups;

		/// <summary>
		/// Reads the current state of every drive BitLocker can manage. Requires administrator rights.
		/// </summary>
		public static List<Drive> GetDrives()
		{
			return Invoke(() =>
			{
				IDictionary<string, ulong> sizes = ReadSizes();
				IDictionary<Guid, DateTime> backups = ReadBackups();
				return ReadDrives()
					.Select(d => new Drive(d, sizes, backups))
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

		internal static string DescribeHasPassword(ICollection<KeyProtectorType> protectors)
		{
			if (protectors.Contains(KeyProtectorType.Passphrase))
				return "Yes";
			// An unreadable protector is reported as unknown, and might be a password.
			if (protectors.Count == 0 || protectors.Contains(KeyProtectorType.UnknownOrOtherProtectorType))
				return "";
			return "No";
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

		/// <summary>
		/// Maps recovery key IDs to when Windows last logged saving them to a Microsoft account.
		/// </summary>
		private static IDictionary<Guid, DateTime> GetAccountBackups()
		{
			var backups = new Dictionary<Guid, DateTime>();
			try
			{
				var query = new EventLogQuery("Microsoft-Windows-BitLocker/BitLocker Management", PathType.LogName,
					"*[System[Provider[@Name='Microsoft-Windows-BitLocker-API'] and (EventID=828 or EventID=897)]]");
				using (var reader = new EventLogReader(query))
				using (var selector = new EventLogPropertySelector(new[] { "Event/EventData/Data[@Name='ProtectorGUID']" }))
				{
					// Oldest first, so the latest backup of each key wins.
					for (EventRecord record = reader.ReadEvent(); record != null; record = reader.ReadEvent())
					{
						using (record)
						{
							object id = ((EventLogRecord)record).GetPropertyValues(selector)[0];
							if (record.TimeCreated.HasValue && Guid.TryParse(id?.ToString(), out Guid key))
								backups[key] = record.TimeCreated.Value;
						}
					}
				}
			}
			catch (Exception ex) when (ex is EventLogException || ex is UnauthorizedAccessException)
			{
				// This is only advice, so carry on without it.
			}
			return backups;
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
