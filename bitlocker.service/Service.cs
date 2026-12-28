using System;
using System.ServiceProcess;
using BitLocker.Lib;

namespace BitlockerService
{
	/// <summary>
	/// Does the work that needs administrator rights, so the app doesn't have to run with them.
	/// </summary>
	internal class Service : ServiceBase
	{
		private PipeServer _server;

		public Service()
		{
			ServiceName = InstalledService.ServiceName;
		}

		protected override void OnStart(string[] args)
		{
			try
			{
				ProtectedFolder.Prepare();
			}
			catch (Exception ex) when (ProtectedFolder.IsFileFailure(ex))
			{
				EventLog.WriteEntry("The folder for saved files couldn't be checked. " + ex.Message, System.Diagnostics.EventLogEntryType.Error);
			}
			try
			{
				// With the service, the app no longer needs administrator rights.
				StartupTask.RemoveForAllUsers();
			}
			catch (BitlockerException ex)
			{
				EventLog.WriteEntry("Tasks from a standalone app couldn't be removed. " + ex.Message, System.Diagnostics.EventLogEntryType.Error);
			}
			_server = new PipeServer(PipeMessage.PipeName, new DriveService(needsProof: true), Caller.IsOurApp, Handshake.CreateSecret());
			_server.Start();
		}

		protected override void OnStop() => _server?.Dispose();
	}
}
