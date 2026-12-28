using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Xml;
using System.Xml.Linq;
using BDEWrapper;

namespace BitLocker.Lib
{
	internal enum StartupLockState
	{
		Off,
		On,

		/// <summary>On, but the drive was in use the last time, so it couldn't be locked.</summary>
		Failed,
	}

	/// <summary>
	/// The drives to lock each time Windows starts, for editions that can't turn off auto-unlock. The service locks them, or
	/// without it, the app does when it runs at startup.
	/// </summary>
	internal static class StartupLock
	{
		private const string FileName = "startup.xml";
		private const int Attempts = 10;

		// The service handles several requests at once.
		private static readonly object Gate = new object();

		/// <summary>Returns the state for each volume ID that was chosen, including drives that aren't connected.</summary>
		public static IDictionary<string, StartupLockState> GetAll()
		{
			XElement settings = Load();
			var states = new Dictionary<string, StartupLockState>(StringComparer.OrdinalIgnoreCase);
			foreach (XElement drive in settings.Elements("drive"))
			{
				states[(string)drive.Attribute("id") ?? ""] = (bool?)drive.Attribute("failed") == true ? StartupLockState.Failed
					: StartupLockState.On;
			}
			return states;
		}

		public static void Set(string deviceID, bool on)
		{
			Change(settings =>
			{
				Find(settings, deviceID)?.Remove();
				if (on)
					settings.Add(new XElement("drive", new XAttribute("id", deviceID)));
			});
		}

		/// <summary>Locks the chosen drives as Windows starts, or as someone signs in.</summary>
		public static void LockAll()
		{
			// After that long, a drive may be locked because the user locked it, and then opened again.
			LockAll(GetTickCount64() < TimeSpan.FromMinutes(5).TotalMilliseconds, () => Thread.Sleep(1000));
		}

		/// <summary>
		/// Locks the chosen drives, trying for a while if something is using one. Never forces a drive closed.
		/// </summary>
		/// <param name="waitForWindows">
		/// Whether Windows may not have opened the drives yet. Otherwise a locked drive is left alone, so that it isn't
		/// locked again just after the user opens it.
		/// </param>
		/// <param name="pause">Waits between attempts.</param>
		public static void LockAll(bool waitForWindows, Action pause)
		{
			var waiting = new HashSet<string>(
				Bitlocker.ReadStartupLocks().Where(s => s.Value != StartupLockState.Off).Select(s => s.Key),
				StringComparer.OrdinalIgnoreCase);
			var inUse = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			var results = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
			for (int attempt = 0; attempt < Attempts && waiting.Count > 0; attempt++)
			{
				if (attempt > 0)
					pause();
				foreach (EncryptedDrive drive in ReadDrives().Where(d => waiting.Contains(d.DeviceID)))
				{
					bool? locked = TryLock(drive, out bool wasLocked);
					if (locked == true && (!wasLocked || !waitForWindows))
						waiting.Remove(drive.DeviceID);
					if (locked == false)
						inUse.Add(drive.DeviceID);
					else if (locked == true)
						inUse.Remove(drive.DeviceID);
					if (locked != null)
						results[drive.DeviceID] = inUse.Contains(drive.DeviceID);
				}
			}
			SaveResults(results);
		}

		internal static Action<IDictionary<string, bool>> SaveResults = results => Change(settings =>
		{
			foreach (KeyValuePair<string, bool> result in results)
				Find(settings, result.Key)?.SetAttributeValue("failed", result.Value);
		});

		/// <summary>Returns whether the drive is now locked, or null if it couldn't be read.</summary>
		private static bool? TryLock(EncryptedDrive drive, out bool wasLocked)
		{
			wasLocked = false;
			try
			{
				wasLocked = drive.LockStatus == LockedStatus.Locked;
				return wasLocked || drive.Lock(false) == OperationResults.S_OK;
			}
			catch (Exception ex) when (ex is ArgumentException || Bitlocker.IsWmiFailure(ex))
			{
				return null;
			}
		}

		private static List<EncryptedDrive> ReadDrives()
		{
			try
			{
				return Bitlocker.ReadDrives().ToList();
			}
			catch (Exception ex) when (Bitlocker.IsWmiFailure(ex))
			{
				return new List<EncryptedDrive>(); // Windows may still be starting.
			}
		}

		private static XElement Find(XElement settings, string deviceID) => settings.Elements("drive")
			.FirstOrDefault(d => string.Equals((string)d.Attribute("id"), deviceID, StringComparison.OrdinalIgnoreCase));

		private static XElement Load()
		{
			string path = ProtectedFolder.GetFile(FileName);
			try
			{
				lock (Gate)
				{
					XElement settings = System.IO.File.Exists(path) ? XElement.Load(path) : new XElement("startup");
					// Earlier versions could switch the whole list off. Leave those drives open.
					if ((bool?)settings.Attribute("on") == false)
						settings.RemoveAll();
					return settings;
				}
			}
			catch (Exception ex) when (ProtectedFolder.IsFileFailure(ex) || ex is XmlException)
			{
				throw new BitlockerException("The list of drives to lock at startup couldn't be read: " + ex.Message.Trim(), ex);
			}
		}

		private static void Change(Action<XElement> change)
		{
			lock (Gate)
			{
				XElement settings = Load();
				change(settings);
				try
				{
					ProtectedFolder.Save(FileName, settings);
				}
				catch (Exception ex) when (ProtectedFolder.IsFileFailure(ex))
				{
					throw new BitlockerException("The list of drives to lock at startup couldn't be saved: " + ex.Message.Trim(), ex);
				}
			}
		}

		[DllImport("kernel32.dll")]
		private static extern ulong GetTickCount64();
	}
}
