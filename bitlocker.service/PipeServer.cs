using System;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using BitLocker.Lib;

namespace BitlockerService
{
	/// <summary>
	/// Accepts requests from the app, checks who sent them, and passes them on.
	/// </summary>
	internal sealed class PipeServer : IDisposable
	{
		private const int Listeners = 4;
		internal static TimeSpan FailedUnlockDelay = TimeSpan.FromSeconds(1);
		private static readonly TimeSpan MessageTimeout = TimeSpan.FromSeconds(5);

		private readonly string _pipeName;
		private readonly IDriveService _drives;
		private readonly Func<int, bool> _isOurApp;
		private readonly byte[] _secret;
		private readonly object _gate = new object();
		private readonly CancellationTokenSource _stop = new CancellationTokenSource();

		/// <param name="isOurApp">Whether a process is the app this service was installed with.</param>
		/// <param name="secret">What the app has to know, as well as being our app.</param>
		public PipeServer(string pipeName, IDriveService drives, Func<int, bool> isOurApp, byte[] secret)
		{
			_pipeName = pipeName;
			_drives = drives;
			_isOurApp = isOurApp;
			_secret = secret;
		}

		public void Start()
		{
			for (int i = 0; i < Listeners; i++)
				Task.Run(ListenAsync);
		}

		public void Dispose() => _stop.Cancel();

		private async Task ListenAsync()
		{
			while (!_stop.IsCancellationRequested)
			{
				try
				{
					using (NamedPipeServerStream pipe = CreatePipe())
					{
						await pipe.WaitForConnectionAsync(_stop.Token).ConfigureAwait(false);
						await RespondAsync(pipe).ConfigureAwait(false);
					}
				}
				catch (OperationCanceledException)
				{
					// The service is stopping, or the app took too long.
				}
				catch (Exception)
				{
					// Whatever a caller sends, keep listening: if this stopped, any program could silence the service. The delay avoids a busy loop if every one fails.
					await Task.Delay(200).ConfigureAwait(false);
				}
			}
		}

		private NamedPipeServerStream CreatePipe()
		{
			return new NamedPipeServerStream(_pipeName, PipeDirection.InOut, Listeners, PipeTransmissionMode.Byte,
				PipeOptions.Asynchronous, 0, 0, GetSecurity());
		}

		internal static PipeSecurity GetSecurity()
		{
			var security = new PipeSecurity();
			void Add(IdentityReference account, PipeAccessRights rights, AccessControlType type) =>
				security.AddAccessRule(new PipeAccessRule(account, rights, type));

			// Not from other computers.
			Add(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny);
			Add(new SecurityIdentifier(WellKnownSidType.InteractiveSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow);
			// Only this account can create more pipes with the same name.
			Add(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow);
			return security;
		}

		private async Task RespondAsync(NamedPipeServerStream pipe)
		{
			byte[] challenge = Handshake.CreateChallenge();
			Request request;
			using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token))
			{
				timeout.CancelAfter(MessageTimeout);
				// Closing the pipe is what ends a read that has already started.
				using (timeout.Token.Register(pipe.Dispose))
				{
					await PipeMessage.WriteAsync(pipe, new Hello { Challenge = challenge }, timeout.Token).ConfigureAwait(false);
					request = await PipeMessage.ReadAsync<Request>(pipe, PipeMessage.MaxRequest, timeout.Token).ConfigureAwait(false);
				}
			}

			Response response;
			if (!_isOurApp(InstalledService.GetClientProcessID(pipe.SafePipeHandle)) || !Handshake.IsCorrect(_secret, challenge, request.Answer))
				response = new Response { Error = "The BitLocker Manager service only accepts requests from its own app." };
			else
				response = Handle(request);

			using (var timeout = new CancellationTokenSource(MessageTimeout))
			using (timeout.Token.Register(pipe.Dispose))
			{
				await PipeMessage.WriteAsync(pipe, response, timeout.Token).ConfigureAwait(false);
				pipe.WaitForPipeDrain();
			}
		}

		internal Response Handle(Request request)
		{
			// One at a time: checking a password needs a lot of memory, and this also slows down guessing.
			lock (_gate)
			{
				try
				{
					return Run(request);
				}
				catch (BitlockerException ex)
				{
					// Slows down guessing. Nothing else can be tried until this is over.
					if (request.Command == Command.Unlock || request.Proof != null)
						Thread.Sleep(FailedUnlockDelay);
					return new Response { Error = ex.Message };
				}
				catch (Exception ex)
				{
					return new Response { Error = "The BitLocker Manager service had a problem: " + ex.Message };
				}
			}
		}

		private Response Run(Request request)
		{
			var response = new Response();
			string secret = request.Secret ?? "";
			switch (request.Command)
			{
				case Command.GetDrives:
					response.Drives = _drives.GetDrives();
					break;
				case Command.Unlock:
					_drives.Unlock(request.DeviceID, secret);
					break;
				case Command.Lock:
					_drives.Lock(request.DeviceID);
					break;
				case Command.SetPassword:
					_drives.SetPassword(request.DeviceID, secret, request.Proof);
					break;
				case Command.RemoveAppPassword:
					_drives.RemoveAppPassword(request.DeviceID, request.Proof);
					break;
				case Command.DisableAutoUnlock:
					response.Result = _drives.DisableAutoUnlock(request.DeviceID);
					break;
				case Command.StopLockingAtStartup:
					_drives.StopLockingAtStartup(request.DeviceID, request.Proof);
					break;
				default:
					throw new BitlockerException("The service doesn't know how to do that. Install the app again.");
			}
			return response;
		}
	}
}
