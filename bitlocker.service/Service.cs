using System;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Threading.Tasks;
using BitLocker.Lib;

namespace BitlockerService
{
	/// <summary>
	/// Does the work that needs administrator rights, so the app doesn't have to run with them.
	/// </summary>
	internal class Service : ServiceBase
	{
		private readonly object _startupGate = new object();
		private PipeServer _server;

		public Service()
		{
			ServiceName = InstalledService.ServiceName;
			CanHandleSessionChangeEvent = true;
		}

		protected override void OnStart(string[] args)
		{
			try
			{
				StartupTask.ReplaceOldTasks();
				// The service does the locking, and the app no longer needs administrator rights.
				StartupTask.RemoveForAllUsers();
			}
			catch (BitlockerException ex)
			{
				EventLog.WriteEntry("Tasks from a standalone app couldn't be replaced. " + ex.Message, System.Diagnostics.EventLogEntryType.Error);
			}
			_server = new PipeServer(PipeMessage.PipeName, new DriveService(needsProof: true), Caller.IsOurApp, Handshake.CreateSecret());
			_server.Start();
			if (GetTickCount64() < TimeSpan.FromMinutes(5).TotalMilliseconds) // Not if it's only being updated or restarted
				LockDrives();
		}

		protected override void OnSessionChange(SessionChangeDescription change)
		{
			// After a shutdown with Fast Startup, Windows resumes services instead of starting them.
			if (change.Reason == SessionChangeReason.SessionLogon)
				LockDrives();
		}

		protected override void OnStop() => _server?.Dispose();

		private void LockDrives()
		{
			Task.Run(() =>
			{
				try
				{
					lock (_startupGate)
						StartupLock.LockAll();
				}
				catch (BitlockerException ex)
				{
					EventLog.WriteEntry("Drives couldn't be locked at startup. " + ex.Message, System.Diagnostics.EventLogEntryType.Error);
				}
			});
		}

		[DllImport("kernel32.dll")]
		private static extern ulong GetTickCount64();
	}
}
