using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace BitLocker.Lib
{
	/// <summary>A program that has something open on a drive.</summary>
	internal class DriveUser
	{
		public int ProcessID;

		/// <summary>The name of its file, such as TGitCache.exe.</summary>
		public string Name;
	}

	/// <summary>
	/// Finds the programs that stop a drive from being locked. Windows can only say which programs use one exact file or
	/// folder, so this looks through everything that is open.
	/// </summary>
	internal static class DriveUsers
	{
		private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(5);
		private static readonly TimeSpan StuckAfter = TimeSpan.FromMilliseconds(250);
		private const int MaxStuck = 50;

		// Asking about some pipes never returns. Each costs a thread, so remember them and don't ask again.
		private static readonly HashSet<Tuple<IntPtr, IntPtr, IntPtr>> Stuck = new HashSet<Tuple<IntPtr, IntPtr, IntPtr>>();
		private static readonly object Gate = new object();

		/// <summary>Finds programs by the drive's DeviceID, which is its volume path. Replaced in tests.</summary>
		internal static Func<string, List<DriveUser>> Find = FindAll;

		internal static List<DriveUser> FindAll(string deviceID)
		{
			lock (Gate)
			{
				var search = new Search(deviceID, ReadHandles());
				DateTime end = DateTime.UtcNow + TimeLimit;
				while (!search.Run(end, StuckAfter, out Handle stuck))
				{
					if (stuck == null || Stuck.Count >= MaxStuck)
						break;
					Stuck.Add(stuck.Key);
				}
				return search.ProcessIDs.Select(Describe).Where(u => u != null).ToList();
			}
		}

		private static DriveUser Describe(int processID)
		{
			using (SafeProcessHandle process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, processID))
			{
				var path = new StringBuilder(1024);
				int length = path.Capacity;
				if (process.IsInvalid || !QueryFullProcessImageName(process, 0, path, ref length))
					return null;
				return new DriveUser { ProcessID = processID, Name = Path.GetFileName(path.ToString()) };
			}
		}

		private class Handle
		{
			public IntPtr Object, ProcessID, Value;
			public Tuple<IntPtr, IntPtr, IntPtr> Key => Tuple.Create(Object, ProcessID, Value);
		}

		/// <summary>Lists the files, folders and pipes that programs have open.</summary>
		private static List<Handle> ReadHandles()
		{
			var all = new List<Handle>();
			var types = new List<ushort>();
			// Our own file shows which of Windows' type numbers means a file. The number changes between versions.
			using (FileStream own = File.OpenRead(typeof(DriveUsers).Assembly.Location))
			{
				IntPtr buffer = IntPtr.Zero;
				try
				{
					int size = 1 << 22, status;
					do
					{
						Marshal.FreeHGlobal(buffer);
						buffer = IntPtr.Zero;
						size *= 2;
						buffer = Marshal.AllocHGlobal(size);
						status = NtQuerySystemInformation(SystemExtendedHandleInformation, buffer, size, out _);
					}
					while (status == STATUS_INFO_LENGTH_MISMATCH && size < 1 << 29);
					if (status != 0)
						return all;

					int pointer = IntPtr.Size;
					long count = Marshal.ReadIntPtr(buffer).ToInt64();
					ushort fileType = 0;
					IntPtr ownID = (IntPtr)Process.GetCurrentProcess().Id, ownValue = own.SafeFileHandle.DangerousGetHandle();
					for (long i = 0; i < count; i++)
					{
						IntPtr entry = new IntPtr(buffer.ToInt64() + 2 * pointer + i * (3 * pointer + 16));
						var handle = new Handle
						{
							Object = Marshal.ReadIntPtr(entry),
							ProcessID = Marshal.ReadIntPtr(entry, pointer),
							Value = Marshal.ReadIntPtr(entry, 2 * pointer),
						};
						ushort type = (ushort)Marshal.ReadInt16(entry, 3 * pointer + 6);
						if (handle.ProcessID == ownID && handle.Value == ownValue)
							fileType = type;
						all.Add(handle);
						types.Add(type);
					}
					return all.Where((h, i) => types[i] == fileType && h.ProcessID != ownID && h.ProcessID.ToInt64() > 4).ToList();
				}
				finally
				{
					Marshal.FreeHGlobal(buffer);
				}
			}
		}

		/// <summary>Goes through the handles on another thread, which is replaced if it gets stuck on one.</summary>
		private class Search
		{
			private readonly string _folder;
			private readonly List<Handle> _handles;
			private readonly HashSet<int> _found = new HashSet<int>();
			private int _next;
			private int _worker;

			public Search(string folder, List<Handle> handles)
			{
				_folder = folder;
				_handles = handles.Where(h => !Stuck.Contains(h.Key)).ToList();
			}

			public List<int> ProcessIDs
			{
				get
				{
					lock (_found)
						return _found.OrderBy(id => id).ToList();
				}
			}

			/// <summary>Returns false if it got stuck on a handle, or ran out of time. Can then be run again to go on.</summary>
			public bool Run(DateTime end, TimeSpan stuckAfter, out Handle stuck)
			{
				stuck = null;
				int worker = Interlocked.Increment(ref _worker);
				var thread = new Thread(() => Work(worker), 256 * 1024) { IsBackground = true, Name = "Find programs using a drive" };
				thread.Start();
				while (true)
				{
					int before = Volatile.Read(ref _next);
					if (thread.Join(stuckAfter))
						return true;
					bool late = DateTime.UtcNow > end;
					lock (_found)
					{
						if (!late && _next != before)
							continue;
						Interlocked.Increment(ref _worker); // Makes the old thread stop, if it ever gets unstuck.
						if (!late && _next > 0)
							stuck = _handles[_next - 1];
						return false;
					}
				}
			}

			private void Work(int worker)
			{
				while (true)
				{
					Handle handle;
					lock (_found)
					{
						if (worker != Volatile.Read(ref _worker) || _next >= _handles.Count)
							return;
						handle = _handles[_next++];
						if (_found.Contains(handle.ProcessID.ToInt32()))
							continue;
					}
					if (IsOnDrive(handle))
					{
						lock (_found)
							_found.Add(handle.ProcessID.ToInt32());
					}
				}
			}

			private bool IsOnDrive(Handle handle)
			{
				using (SafeProcessHandle process = OpenProcess(PROCESS_DUP_HANDLE, false, handle.ProcessID.ToInt32()))
				{
					if (process.IsInvalid || !DuplicateHandle(process, handle.Value, GetCurrentProcess(), out SafeFileHandle copy, 0, false, DUPLICATE_SAME_ACCESS))
						return false;
					using (copy)
					{
						if (GetFileType(copy) != FILE_TYPE_DISK)
							return false;
						var path = new StringBuilder(1024);
						int length = GetFinalPathNameByHandle(copy, path, path.Capacity, VOLUME_NAME_GUID);
						if (length > path.Capacity) // Then this is the size it needs.
						{
							path.Capacity = length;
							length = GetFinalPathNameByHandle(copy, path, path.Capacity, VOLUME_NAME_GUID);
						}
						return length > 0 && path.ToString().StartsWith(_folder, StringComparison.OrdinalIgnoreCase);
					}
				}
			}
		}

		private const int PROCESS_DUP_HANDLE = 0x40;
		private const int PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
		private const int DUPLICATE_SAME_ACCESS = 2;
		private const int FILE_TYPE_DISK = 1;
		private const int VOLUME_NAME_GUID = 1;
		private const int SystemExtendedHandleInformation = 64;
		private const int STATUS_INFO_LENGTH_MISMATCH = unchecked((int)0xC0000004);

		[DllImport("ntdll.dll")]
		private static extern int NtQuerySystemInformation(int type, IntPtr buffer, int size, out int needed);

		[DllImport("kernel32.dll", SetLastError = true)]
		private static extern SafeProcessHandle OpenProcess(int access, bool inherit, int processID);

		[DllImport("kernel32.dll")]
		private static extern IntPtr GetCurrentProcess();

		[DllImport("kernel32.dll", SetLastError = true)]
		private static extern bool DuplicateHandle(SafeProcessHandle sourceProcess, IntPtr source, IntPtr targetProcess, out SafeFileHandle target,
			int access, bool inherit, int options);

		[DllImport("kernel32.dll")]
		private static extern int GetFileType(SafeFileHandle file);

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern int GetFinalPathNameByHandle(SafeFileHandle file, StringBuilder path, int size, int flags);

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern bool QueryFullProcessImageName(SafeProcessHandle process, int flags, StringBuilder path, ref int size);
	}
}
