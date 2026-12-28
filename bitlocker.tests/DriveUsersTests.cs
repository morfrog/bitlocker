using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using BitLocker.Lib;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bitlocker.Tests
{
	/// <summary>
	/// Tests finding real programs, using ones that these tests start.
	/// </summary>
	[TestClass]
	public class DriveUsersTests
	{
		private readonly List<Process> _started = new List<Process>();
		private string _folder;

		[TestInitialize]
		public void CreateFolder()
		{
			_folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "users " + Guid.NewGuid());
			Directory.CreateDirectory(_folder);
		}

		[TestCleanup]
		public void CleanUp()
		{
			foreach (Process process in _started)
			{
				if (!process.HasExited)
					process.Kill();
				process.WaitForExit();
				process.Dispose();
			}
			Directory.Delete(_folder, true);
		}

		/// <summary>Starts a command prompt that waits for input, with a folder open.</summary>
		private Process Start(string program)
		{
			Process process = Process.Start(new ProcessStartInfo(program, "/q /k")
			{
				WorkingDirectory = _folder,
				UseShellExecute = false,
				CreateNoWindow = true,
				RedirectStandardInput = true,
			});
			_started.Add(process);
			return process;
		}

		/// <summary>Gets the path as BitLocker would name it, starting with the volume.</summary>
		private string VolumePath()
		{
			string root = Path.GetPathRoot(_folder);
			var volume = new StringBuilder(100);
			Assert.IsTrue(GetVolumeNameForVolumeMountPoint(root, volume, volume.Capacity));
			return volume + _folder.Substring(root.Length);
		}

		private DriveUser Find(Process process)
		{
			// It opens the folder as it starts, which can take a moment.
			for (int i = 0; i < 20; i++)
			{
				DriveUser user = DriveUsers.FindAll(VolumePath()).SingleOrDefault(u => u.ProcessID == process.Id);
				if (user != null)
					return user;
				Thread.Sleep(100);
			}
			return null;
		}

		[TestMethod]
		public void AProgramWithAFolderOpenIsFound()
		{
			Process process = Start(Path.Combine(Environment.SystemDirectory, "cmd.exe"));
			Assert.AreEqual("cmd.exe", Find(process)?.Name, ignoreCase: true);
		}

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern bool GetVolumeNameForVolumeMountPoint(string root, StringBuilder volume, int size);
	}
}
