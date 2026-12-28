using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using BDEWrapper;
using Microsoft.Win32;

namespace BitLocker.Lib
{
	public class Bitlocker
	{
		/// <summary>
		/// A drive that can be acted on. Its details are from when it was read. Call GetDrives again to refresh them.
		/// </summary>
		public class Drive : DriveDetails
		{
			private readonly EncryptedDrive _drive;

			// The recovery key to save when setting a password for this app.
			private readonly Guid _recoveryKey;

			// The recovery key already saved for this app, if any.
			private readonly Guid? _savedKey;

			internal Drive(EncryptedDrive drive, IDictionary<string, ulong> sizes, IDictionary<Guid, DateTime> backups)
			{
				_drive = drive;
				DeviceID = drive.DeviceID;
				Name = drive.DriveLetter ?? Strings.Get("NoLetter");
				Size = sizes.TryGetValue(DeviceID, out ulong size) ? size : (ulong?)null;

				try
				{
					Locked = drive.LockStatus == LockedStatus.Locked;
					Status = Locked ? Strings.Get("Locked") : DescribeUnlocked(drive);
					CanLock = !Locked
						&& !IsSystemDrive(drive.DriveLetter)
						&& drive.ProtectionStatus == ProtectionStatus.ProtectionOn;

					// This can't be read for locked drives or the Windows drive, so it stays off for those.
					if (!Locked && drive.IsAutoUnlockEnabled(out bool autoUnlock) == OperationResults.S_OK)
						AutoUnlock = autoUnlock && !Watched.ContainsKey(DeviceID); // It's about to be turned off again.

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
						_savedKey = keys.Where(SavedKeys.Exists).Cast<Guid?>().FirstOrDefault();
						// Setting the password again should replace the one already saved.
						_recoveryKey = _savedKey ?? key;
						RecoveryKeyID = key.ToString().Substring(0, 8).ToUpperInvariant();
						RecoveryKeyBackedUp = backups.TryGetValue(key, out DateTime time) ? time : (DateTime?)null;
						HasAppPassword = !HasPassword && _savedKey != null;
						if (HasAppPassword)
							HasPasswordText = Strings.Get("ThisAppOnly");
					}
				}
				catch (Exception ex) when (ex is ArgumentException || IsWmiFailure(ex))
				{
					// One unreadable drive should not hide the others.
					Status = Status ?? Strings.Get("Unknown");
				}
			}

			/// <summary>
			/// Unlocks the drive with either its password or its 48-digit recovery key.
			/// </summary>
			public void Unlock(string passwordOrRecoveryKey)
			{
				OpenDrive(passwordOrRecoveryKey);
				// Windows Home won't lock a drive that has auto-unlock on, so it was off. Drives with a password in Windows
				// weren't encrypted by Device Encryption, so Windows leaves those alone.
				if (Locked && !EditionCanDisableAutoUnlock && !HasPassword)
				{
					Watched[DeviceID] = true;
					InBackground(KeepAutoUnlockOff);
				}
			}

			/// <summary>
			/// Windows Home turns auto-unlock on again a few seconds after a drive is unlocked. Waits for that, and turns it off.
			/// </summary>
			private void KeepAutoUnlockOff()
			{
				try
				{
					for (DateTime end = DateTime.UtcNow + WatchFor; DateTime.UtcNow < end; Thread.Sleep(WatchEvery))
					{
						bool enabled = false;
						if (Invoke(() => _drive.IsAutoUnlockEnabled(out enabled)) != OperationResults.S_OK || !enabled)
							continue;
						Thread.Sleep(WatchEvery); // Let Windows finish.
						DeleteAutoUnlockKey();
						return;
					}
				}
				catch (BitlockerException)
				{
					// The drive has probably gone.
				}
				finally
				{
					Watched.TryRemove(DeviceID, out _); // If auto-unlock is still on, the list should show it.
				}
			}

			private void OpenDrive(string passwordOrRecoveryKey)
			{
				string recoveryKey = NormalizeRecoveryKey(passwordOrRecoveryKey);
				string incorrect = Strings.Join(Strings.Get("WrongPassword"), DescribeMistypedKey(passwordOrRecoveryKey));
				if (recoveryKey == null && _savedKey != null)
				{
					UnlockWithSavedKey(passwordOrRecoveryKey, incorrect);
					return;
				}

				OperationResults result = Invoke(() => recoveryKey != null
					? _drive.UnlockWithNumericalPassword(recoveryKey)
					: _drive.UnlockWithPassphrase(passwordOrRecoveryKey));

				switch (result)
				{
					case OperationResults.S_OK:
						return;
					case OperationResults.FVE_E_FAILED_AUTHENTICATION:
						throw new BitlockerException(recoveryKey != null
							? Strings.Get("WrongKey")
							: incorrect);
					case OperationResults.FVE_E_PROTECTOR_NOT_FOUND:
						throw new BitlockerException(recoveryKey != null
							? Strings.Get("NoKeyOnDrive")
							: Strings.Join(Strings.Get("NoPasswordOnDrive"), DescribeMistypedKey(passwordOrRecoveryKey)));
					default:
						throw new BitlockerException(DescribeError(result));
				}
			}

			private void UnlockWithSavedKey(string password, string incorrect)
			{
				if (HasPassword && Invoke(() => _drive.UnlockWithPassphrase(password)) == OperationResults.S_OK)
					return;

				string recoveryKey = SavedKeys.Read(_savedKey.Value, password);
				if (recoveryKey == null)
					throw new BitlockerException(incorrect);

				OperationResults result = Invoke(() => _drive.UnlockWithNumericalPassword(recoveryKey));
				if (result == OperationResults.FVE_E_FAILED_AUTHENTICATION)
					throw new BitlockerException(Strings.Get("SavedKeyOutdated"));
				if (result != OperationResults.S_OK)
					throw new BitlockerException(DescribeError(result));
			}

			/// <summary>
			/// Gives the drive a password, or if this edition of Windows can't, one that works in this app only.
			/// Any recovery key it has keeps working.
			/// </summary>
			public void SetPassword(string password)
			{
				// Unlock would mistake a password like this for a recovery key.
				if (NormalizeRecoveryKey(password) != null)
					throw new BitlockerException(Strings.Get("LooksLikeKey"));

				if (!EditionCanAddPasswords)
				{
					SaveRecoveryKey(password);
					return;
				}

				OperationResults result = Invoke(() => _drive.ProtectKeyWithPassphrase(password, out _));
				if (result == OperationResults.EditionNotSupported)
					throw new BitlockerException(Strings.Get("EditionCantAdd"));
				if (result != OperationResults.S_OK)
					throw new BitlockerException(DescribeError(result));
				// The new password works everywhere, so the old one for this app should stop working.
				if (_savedKey != null)
					SavedKeys.Delete(_savedKey.Value);
			}

			private void SaveRecoveryKey(string password)
			{
				if (!HasRecoveryKey)
					throw new BitlockerException(Strings.Get("AppPasswordNeedsKey"));

				SavedKeys.Save(_recoveryKey, ReadRecoveryKey(_recoveryKey), password);
			}

			private string ReadRecoveryKey(Guid keyID)
			{
				string recoveryKey = null;
				OperationResults result = Invoke(() =>
				{
					KeyProtector protector = _drive.KeyProtectors.FirstOrDefault(k => Guid.Parse(k.VolumeKeyProtectorID) == keyID);
					return protector?.GetNumericalPassword(out recoveryKey) ?? OperationResults.FVE_E_PROTECTOR_NOT_FOUND;
				});
				if (result != OperationResults.S_OK)
					throw new BitlockerException(DescribeError(result));
				return NormalizeRecoveryKey(recoveryKey ?? "") ?? throw new BitlockerException(Strings.Get("KeyNotReturned"));
			}

			/// <summary>
			/// Checks that someone knows the drive's password or a recovery key. Throws if not.
			/// </summary>
			public void CheckOwner(string passwordOrRecoveryKey)
			{
				if (!HasPasswordOrAppPassword && !HasRecoveryKey)
					throw new BitlockerException(Strings.Get("CantProveOwner"));
				if (string.IsNullOrEmpty(passwordOrRecoveryKey))
					throw new BitlockerException(Strings.Get("EnterProof"));

				if (Locked)
				{
					// Windows can check it by opening the drive.
					OpenDrive(passwordOrRecoveryKey);
					Invoke(() => _drive.Lock(false));
					return;
				}

				string recoveryKey = NormalizeRecoveryKey(passwordOrRecoveryKey);
				if (recoveryKey != null)
				{
					List<Guid> keys = Invoke(() => _drive.KeyProtectors.Where(k => k.Type == KeyProtectorType.NumericalPassword)
						.Select(k => Guid.Parse(k.VolumeKeyProtectorID)).ToList());
					if (!keys.Any(k => ReadRecoveryKey(k) == recoveryKey))
						throw new BitlockerException(Strings.Get("WrongKey"));
				}
				else if (HasAppPassword)
				{
					if (SavedKeys.Read(_savedKey.Value, passwordOrRecoveryKey) == null)
						throw new BitlockerException(Strings.Join(Strings.Get("WrongPassword"), DescribeMistypedKey(passwordOrRecoveryKey)));
				}
				else
				{
					throw new BitlockerException(Strings.Join(Strings.Get(HasPassword ? "CantCheckPassword" : "UseRecoveryKey"), DescribeMistypedKey(passwordOrRecoveryKey)));
				}
			}

			/// <summary>
			/// Deletes the password for this app, so the drive needs its recovery key again. Doesn't affect a password that the
			/// drive itself has.
			/// </summary>
			/// <param name="recoveryKey">Always checked, so nobody is left without a way in.</param>
			public void RemoveAppPassword(string recoveryKey)
			{
				if (!IsRecoveryKey(recoveryKey))
					throw new BitlockerException(Strings.Join(Strings.Get("UseRecoveryKey"), DescribeMistypedKey(recoveryKey ?? "")));
				CheckOwner(recoveryKey);
				// Each recovery key could have its own.
				foreach (Guid key in Invoke(() => _drive.KeyProtectors.Where(k => k.Type == KeyProtectorType.NumericalPassword)
					.Select(k => Guid.Parse(k.VolumeKeyProtectorID)).ToList()))
					SavedKeys.Delete(key);
			}

			/// <summary>
			/// Stops Windows unlocking the drive by itself. It stays open until it is next locked or Windows restarts.
			/// If this edition of Windows refuses, deletes the key that Windows saved to open it instead.
			/// </summary>
			public void DisableAutoUnlock()
			{
				if (!HasPassword && !HasRecoveryKey)
					throw new BitlockerException(Strings.Join(Strings.Get("NoOtherWayIn"), CanSetPassword ? Strings.Get("SetPasswordFirst") : ""));

				OperationResults result = Invoke(() => _drive.DisableAutoUnlock());
				if (result == OperationResults.EditionNotSupported)
				{
					// Windows saves a new key if it goes on encrypting after this one is deleted.
					var conversion = ConversionStatus.FullyEncrypted;
					if (Invoke(() => _drive.GetConversionStatus(out conversion)) == OperationResults.S_OK && conversion != ConversionStatus.FullyEncrypted)
						throw new BitlockerException(Strings.Get("StillEncrypting"));
					if (!DeleteAutoUnlockKey())
						throw new BitlockerException(Strings.Get("AutoUnlockStaysOn"));
				}
				else if (result != OperationResults.S_OK)
				{
					throw new BitlockerException(DescribeError(result));
				}
			}

			/// <summary>For editions that refuse to turn off auto-unlock. Returns whether it's now off.</summary>
			private bool DeleteAutoUnlockKey()
			{
				string id = null;
				Invoke(() =>
				{
					id = _drive.PersistentVolumeID;
					return OperationResults.S_OK;
				});
				byte[] deleted = AutoUnlockKey.Delete(id);
				if (deleted == null)
					return false;
				bool enabled = true;
				if (Invoke(() => _drive.IsAutoUnlockEnabled(out enabled)) == OperationResults.S_OK && !enabled)
					return true;
				AutoUnlockKey.Restore(id, deleted);
				return false;
			}

			/// <summary>
			/// Locks the drive. Fails if any files on it are open.
			/// </summary>
			public void Lock()
			{
				OperationResults result = Invoke(() => _drive.Lock(false));
				// Windows has just turned auto-unlock on, and it hasn't been turned off again yet.
				if (result == OperationResults.FVE_E_AUTO_UNLOCK_PREVENTS_LOCK && Watched.ContainsKey(DeviceID) && DeleteAutoUnlockKey())
					result = Invoke(() => _drive.Lock(false));
				if (result == OperationResults.E_ACCESSDENIED)
				{
					string users = DescribeUsers(DriveUsers.Find(DeviceID));
					throw new BitlockerException(users == null ? Strings.Get("DriveInUse") : Strings.Get("DriveInUseBy", users));
				}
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

		/// <summary>
		/// Whether this edition of Windows can turn off auto-unlock. Windows Home refuses, and won't delete the key that
		/// auto-unlock uses either.
		/// </summary>
		// Elsewhere, the app deletes the key that Windows saved instead.
		public static bool EditionCanDisableAutoUnlock => EditionCanAddPasswords;

		// The drives being watched by KeepAutoUnlockOff.
		internal static readonly ConcurrentDictionary<string, bool> Watched = new ConcurrentDictionary<string, bool>();

		// How to keep auto-unlock off after unlocking a drive. Replaced in tests.
		internal static Action<Action> InBackground = action => Task.Run(action);
		internal static TimeSpan WatchFor = TimeSpan.FromMinutes(1);
		internal static TimeSpan WatchEvery = TimeSpan.FromSeconds(1);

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

		/// <summary>Whether text has the form of a recovery key. It may not be the right one.</summary>
		public static bool IsRecoveryKey(string text) => NormalizeRecoveryKey(text ?? "") != null;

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

		/// <summary>
		/// Explains what is wrong with text that was probably meant to be a recovery key, or returns nothing. It is still
		/// tried as a password first, as a password could look like this.
		/// </summary>
		internal static string DescribeMistypedKey(string text)
		{
			int digits = text.Count(c => c >= '0' && c <= '9');
			if (digits < 30 || NormalizeRecoveryKey(text) != null || !Regex.IsMatch(text, @"\A[0-9\s-]+\z"))
				return "";
			return digits == 48
				? Strings.Get("MistypedGroups")
				: Strings.Get("MistypedDigits", digits);
		}

		internal static string FormatSize(ulong bytes)
		{
			const int largest = 5; // Petabytes
			double value = bytes;
			int unit = 0;
			while (value >= 1024 && unit < largest)
			{
				value /= 1024;
				unit++;
			}
			return Strings.Get("Size_" + unit, value.ToString(value < 10 && unit > 0 ? "0.0" : "0", UserLanguage.Formats));
		}

		private static string DescribeUnlocked(EncryptedDrive drive)
		{
			if (drive.GetConversionStatus(out ConversionStatus status) != OperationResults.S_OK)
				return Strings.Get("Unknown");

			switch (status)
			{
				case ConversionStatus.FullyDecrypted: return Strings.Get("NotEncrypted");
				case ConversionStatus.EncryptionInProgress: return Strings.Get("Encrypting");
				case ConversionStatus.DecryptionInProgress: return Strings.Get("Decrypting");
				case ConversionStatus.EncryptionPaused: return Strings.Get("EncryptionPaused");
				case ConversionStatus.DecryptionPaused: return Strings.Get("DecryptionPaused");
				case ConversionStatus.FullyEncrypted:
					return drive.ProtectionStatus == ProtectionStatus.ProtectionOn
						? Strings.Get("UnlockedStatus")
						: Strings.Get("UnlockedUnprotected");
				default: return Strings.Get("Unknown");
			}
		}

		internal static string DescribeHasPassword(ICollection<KeyProtectorType> protectors)
		{
			if (protectors.Contains(KeyProtectorType.Passphrase))
				return Strings.Get("Yes");
			// An unreadable protector is reported as unknown, and might be a password.
			if (protectors.Count == 0 || protectors.Contains(KeyProtectorType.UnknownOrOtherProtectorType))
				return "";
			return Strings.Get("No");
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

		internal static bool IsWmiFailure(Exception ex)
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
					throw new BitlockerException(Strings.Get("NeedsAdministrator"), ex);
				if (code == ManagementStatus.InvalidNamespace || code == ManagementStatus.InvalidClass)
					throw new BitlockerException(Strings.Get("NotAvailable"), ex);
				if (code == ManagementStatus.NotFound)
					throw new BitlockerException(Strings.Get("Disconnected"), ex);
				throw new BitlockerException(Strings.Get("WindowsFailed", ex.Message.Trim()), ex);
			}
		}

		private static string DescribeUsers(List<DriveUser> users) => users.Count == 0 ? null
			: Strings.List(users.Select(u => u.Name).Distinct(StringComparer.OrdinalIgnoreCase));

		private static string DescribeError(OperationResults result)
		{
			return $"{new Win32Exception(unchecked((int)result)).Message} (0x{(uint)result:X8})";
		}
	}
}
