using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;

namespace BitLocker.Lib
{
	/// <summary>The service isn't there to talk to. Installing it should fix this.</summary>
	public class ServiceUnavailableException : BitlockerException
	{
		public ServiceUnavailableException(string message) : base(message)
		{
		}
	}

	/// <summary>
	/// Asks the Windows service to do the work, so the app doesn't need administrator rights itself.
	/// </summary>
	public class ServiceClient : IDriveService
	{
		private const int ConnectTimeout = 10000;

		private readonly string _pipeName;
		private readonly Func<int> _getServiceProcessID;
		private readonly Func<byte[]> _readSecret;

		public ServiceClient() : this(PipeMessage.PipeName, FindService, Handshake.ReadSecret)
		{
		}

		internal ServiceClient(string pipeName, Func<int> getServiceProcessID, Func<byte[]> readSecret)
		{
			_pipeName = pipeName;
			_getServiceProcessID = getServiceProcessID;
			_readSecret = readSecret;
		}

		public bool NeedsProof => true;

		public List<DriveDetails> GetDrives() => Send(new Request { Command = Command.GetDrives }).Drives ?? new List<DriveDetails>();

		public void Unlock(string deviceID, string passwordOrRecoveryKey) =>
			Send(new Request { Command = Command.Unlock, DeviceID = deviceID, Secret = passwordOrRecoveryKey });

		public void Lock(string deviceID) => Send(new Request { Command = Command.Lock, DeviceID = deviceID });

		public void SetPassword(string deviceID, string password, string proof = null) =>
			Send(new Request { Command = Command.SetPassword, DeviceID = deviceID, Secret = password, Proof = proof });

		public void RemoveAppPassword(string deviceID, string recoveryKey) =>
			Send(new Request { Command = Command.RemoveAppPassword, DeviceID = deviceID, Proof = recoveryKey });

		public bool DisableAutoUnlock(string deviceID) =>
			Send(new Request { Command = Command.DisableAutoUnlock, DeviceID = deviceID }).Result;

		public void StopLockingAtStartup(string deviceID, string proof = null) =>
			Send(new Request { Command = Command.StopLockingAtStartup, DeviceID = deviceID, Proof = proof });

		private Response Send(Request request)
		{
			// So that its messages can be shown as they are.
			request.Language = UserLanguage.Current;
			request.Formats = CultureInfo.CurrentCulture.Name;
			Response response;
			try
			{
				int service = _getServiceProcessID();
				// The service only needs to know which program is calling, so don't let it act as this user.
				using (var pipe = new NamedPipeClientStream(".", _pipeName, PipeDirection.InOut, PipeOptions.Asynchronous,
					TokenImpersonationLevel.Anonymous))
				{
					pipe.Connect(ConnectTimeout);
					// Another program could have made a pipe with this name first, to collect passwords.
					if (InstalledService.GetServerProcessID(pipe.SafePipeHandle) != service)
						throw new BitlockerException(Strings.Get("ServiceImpostor"));

					response = Task.Run(async () =>
					{
						Hello hello = await PipeMessage.ReadAsync<Hello>(pipe, PipeMessage.MaxRequest, CancellationToken.None).ConfigureAwait(false);
						request.Answer = Handshake.Answer(_readSecret(), hello.Challenge ?? new byte[0]);
						await PipeMessage.WriteAsync(pipe, request, CancellationToken.None).ConfigureAwait(false);
						return await PipeMessage.ReadAsync<Response>(pipe, PipeMessage.MaxResponse, CancellationToken.None).ConfigureAwait(false);
					}).GetAwaiter().GetResult();
				}
			}
			catch (Exception ex) when (ex is IOException || ex is TimeoutException || ex is UnauthorizedAccessException || ex is Win32Exception)
			{
				throw new BitlockerException(Strings.Get("ServiceNoResponse", ex.Message.Trim()), ex);
			}
			if (response.Error != null)
				throw new BitlockerException(response.Error);
			return response;
		}

		private static int FindService()
		{
			int? id = InstalledService.GetProcessID();
			if (id == null)
				throw new ServiceUnavailableException(Strings.Get("ServiceNotInstalled"));
			if (id == 0)
				throw new ServiceUnavailableException(Strings.Get("ServiceNotRunning"));
			// The service refuses any other copy, so explain why before trying.
			if (!InstalledService.IsInstalledCopy)
				throw new ServiceUnavailableException(Strings.Get("NotInstalledCopy"));
			return id.Value;
		}
	}
}
