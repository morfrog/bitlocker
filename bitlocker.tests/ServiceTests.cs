using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using BDEWrapper;
using BitLocker.Lib;
using BitlockerService;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Lib = BitLocker.Lib.Bitlocker;

namespace Bitlocker.Tests
{
	/// <summary>
	/// Tests the app's requests over a real pipe, with the service's side in the same process.
	/// </summary>
	[TestClass]
	public class ServiceTests : TestDrives
	{
		private static readonly byte[] Secret = Handshake.CreateChallenge();
		private static readonly int ThisProcess = System.Diagnostics.Process.GetCurrentProcess().Id;

		private readonly string _pipeName = "bitlocker.tests " + Guid.NewGuid();
		private readonly List<int> _callers = new List<int>();
		private bool _trustCaller = true;
		private PipeServer _server;

		[TestInitialize]
		public void StartServer()
		{
			PipeServer.FailedUnlockDelay = TimeSpan.Zero;
			_server = new PipeServer(_pipeName, new DriveService(needsProof: true), id =>
			{
				_callers.Add(id);
				return _trustCaller;
			}, Secret);
			_server.Start();
		}

		[TestCleanup]
		public void StopServer() => _server.Dispose();

		private ServiceClient Client(byte[] secret = null, int? expectedServer = null) =>
			new ServiceClient(_pipeName, () => expectedServer ?? ThisProcess, () => secret ?? Secret);

		private static string ErrorFrom(Action action) => Assert.ThrowsException<BitlockerException>(action).Message;

		[TestMethod]
		public void DrivesArriveComplete()
		{
			Lib.EditionCanAddPasswords = false;
			StartupLocks[Q.DeviceID] = StartupLockState.Failed;
			Read(R).SetPassword("a password for the app");
			List<DriveDetails> direct = new DriveService().GetDrives();
			List<DriveDetails> received = Client().GetDrives();
			Assert.AreEqual(6, received.Count);
			foreach (PropertyInfo property in typeof(DriveDetails).GetProperties())
			{
				CollectionAssert.AreEqual(direct.Select(property.GetValue).ToList(), received.Select(property.GetValue).ToList(), property.Name);
				// Otherwise a detail that was never copied would look the same on both sides.
				if (property.Name != nameof(DriveDetails.MinimumPasswordLength))
					Assert.IsTrue(received.Select(property.GetValue).Distinct().Count() > 1, property.Name);
			}
			CollectionAssert.AreEqual(new[] { ThisProcess }, _callers);
		}

		[TestMethod]
		public void DrivesUnlockAndLock()
		{
			Client().Unlock(E.DeviceID, SharedPassword);
			Assert.IsFalse(E.IsLocked);
			Client().Lock(E.DeviceID);
			Assert.IsTrue(E.IsLocked);
			Assert.AreEqual("That password is incorrect.", ErrorFrom(() => Client().Unlock(E.DeviceID, "wrong")));
			Assert.AreEqual("The drive is no longer connected.", ErrorFrom(() => Client().Lock("nothing")));
		}

		private static void AssertRefused(string expected, params Action[] actions)
		{
			foreach (Action action in actions)
				StringAssert.Contains(ErrorFrom(action), expected);
		}

		[TestMethod]
		public void AFirstPasswordNeedsTheRecoveryKey()
		{
			AssertRefused("Enter the drive's password or recovery key", () => Client().SetPassword(R.DeviceID, "a new password"),
				() => Client().SetPassword(R.DeviceID, "a new password", ""));
			AssertRefused("doesn't match this drive", () => Client().SetPassword(R.DeviceID, "a new password", RecoveryKeyOfQ));
			AssertRefused("Use this drive's 48-digit recovery key", () => Client().SetPassword(R.DeviceID, "a new password", "a new password"));
			AssertRefused("nothing can show that it's yours", () => Client().SetPassword(S.DeviceID, "a new password", RecoveryKeyOfR));
			AssertRefused("at least 8 characters", () => Client().SetPassword(R.DeviceID, "short", RecoveryKeyOfR));
			AssertLog();
			Client().SetPassword(R.DeviceID, "a new password", RecoveryKeyOfR.Replace("-", " "));
			AssertLog("R: set a new password");
		}

		[TestMethod]
		public void ChangingAPasswordNeedsTheOldOneOrTheKey()
		{
			Lib.EditionCanAddPasswords = false;
			Client().SetPassword(R.DeviceID, "the first password", RecoveryKeyOfR);
			AssertRefused("incorrect", () => Client().SetPassword(R.DeviceID, "the second password", "the second password"));
			AssertRefused("doesn't match", () => Client().SetPassword(R.DeviceID, "the second password", RecoveryKeyOfQ));
			Client().SetPassword(R.DeviceID, "the second password", "the first password");
			AssertRefused("incorrect", () => Client().SetPassword(R.DeviceID, "the third password", "the first password"));
			Client().SetPassword(R.DeviceID, "the third password", RecoveryKeyOfR);
			R.IsLocked = true;
			Client().Unlock(R.DeviceID, "the third password");
			Assert.IsFalse(R.IsLocked);
		}

		[TestMethod]
		public void TurningOffAutoUnlockNeedsNoProof()
		{
			Assert.IsFalse(Client().DisableAutoUnlock(R.DeviceID));
			AssertLog("R: auto-unlock off");
		}

		[TestMethod]
		public void LeavingADriveOpenNeedsProof()
		{
			StartupLocks[Q.DeviceID] = StartupLocks[R.DeviceID] = StartupLockState.On;
			AssertRefused("Enter the drive's password or recovery key", () => Client().StopLockingAtStartup(R.DeviceID));
			AssertRefused("doesn't match", () => Client().StopLockingAtStartup(R.DeviceID, RecoveryKeyOfQ));
			Assert.IsTrue(StartupLocks.Values.All(s => s == StartupLockState.On));

			Client().StopLockingAtStartup(R.DeviceID, RecoveryKeyOfR);
			Assert.IsFalse(StartupLocks.ContainsKey(R.DeviceID));
			Assert.AreEqual(StartupLockState.On, StartupLocks[Q.DeviceID]);
		}

		[TestMethod]
		public void AWindowsPasswordIsOnlyCheckedWhileLocked()
		{
			StartupLocks[Q.DeviceID] = StartupLockState.On;
			AssertRefused("only check this drive's password while it's locked", () => Client().StopLockingAtStartup(Q.DeviceID, "q password"));
			Q.IsLocked = true;
			AssertRefused("incorrect", () => Client().StopLockingAtStartup(Q.DeviceID, "wrong"));
			Assert.IsTrue(Q.IsLocked && StartupLocks.Count == 1);
			Client().StopLockingAtStartup(Q.DeviceID, "q password");
			Assert.IsTrue(Q.IsLocked, "it should be locked again after checking");
			Assert.AreEqual(0, StartupLocks.Count);
		}

		[TestMethod]
		public void RemovingAPasswordNeedsTheKey()
		{
			Lib.EditionCanAddPasswords = false;
			Client().SetPassword(R.DeviceID, "the first password", RecoveryKeyOfR);
			AssertRefused("48-digit recovery key", () => Client().RemoveAppPassword(R.DeviceID, "the first password"), () => Client().RemoveAppPassword(R.DeviceID, null));
			AssertRefused("doesn't match", () => Client().RemoveAppPassword(R.DeviceID, RecoveryKeyOfQ));
			Assert.IsTrue(Read(R).HasAppPassword);
			Client().RemoveAppPassword(R.DeviceID, RecoveryKeyOfR);
			Assert.IsFalse(Read(R).HasAppPassword);
			AssertRefused("doesn't have a password", () =>
			{
				R.IsLocked = true;
				Client().Unlock(R.DeviceID, "the first password");
			});
		}

		[TestMethod]
		public void AStandaloneAppNeedsNoProof()
		{
			new DriveService().SetPassword(R.DeviceID, "a new password");
			AssertLog("R: set a new password");
		}

		[TestMethod]
		public void GuessingIsSlow()
		{
			PipeServer.FailedUnlockDelay = TimeSpan.FromMilliseconds(300);
			foreach (Action guess in new Action[] { () => Client().Unlock(E.DeviceID, "wrong"), () => Client().SetPassword(R.DeviceID, "a new password", "wrong") })
			{
				var watch = System.Diagnostics.Stopwatch.StartNew();
				ErrorFrom(guess);
				Assert.IsTrue(watch.ElapsedMilliseconds >= 290, watch.ElapsedMilliseconds + " ms");
			}
		}

		[TestMethod]
		public void OtherProgramsAreRefused()
		{
			_trustCaller = false;
			StringAssert.Contains(ErrorFrom(() => Client().Unlock(E.DeviceID, SharedPassword)), "only accepts requests from its own app");
			_trustCaller = true;
			StringAssert.Contains(ErrorFrom(() => Client(secret: new byte[32]).Unlock(E.DeviceID, SharedPassword)), "only accepts requests from its own app");
			AssertLog();
			Client().Unlock(E.DeviceID, SharedPassword);
		}

		[TestMethod]
		public void APretendServiceGetsNothing()
		{
			StringAssert.StartsWith(ErrorFrom(() => Client(expectedServer: ThisProcess + 1).Unlock(E.DeviceID, SharedPassword)),
				"Another program is pretending");
			Assert.AreEqual(0, _callers.Count);
			AssertLog();
		}

		[TestMethod]
		public void AnOldAnswerDoesNotWorkAgain()
		{
			byte[] answer = null;
			for (int i = 0; i < 2; i++)
			{
				using (NamedPipeClientStream pipe = Connect())
				{
					Hello hello = PipeMessage.ReadAsync<Hello>(pipe, 1000, CancellationToken.None).Result;
					answer = answer ?? Handshake.Answer(Secret, hello.Challenge);
					PipeMessage.WriteAsync(pipe, new Request { Command = Command.GetDrives, Answer = answer }, CancellationToken.None).Wait();
					Response response = PipeMessage.ReadAsync<Response>(pipe, PipeMessage.MaxResponse, CancellationToken.None).Result;
					Assert.AreEqual(i == 0, response.Error == null);
				}
			}
		}

		[TestMethod]
		public void BadMessagesDoNotStopTheService()
		{
			// More than there are listeners, so a listener that gave up would show.
			for (int i = 0; i < 5; i++)
				Connect().Dispose();
			foreach (byte[] bad in Enumerable.Repeat(new[] { new byte[] { 255, 255, 255, 127 }, new byte[] { 3, 0, 0, 0, 1, 2, 3 }, new byte[] { 1 } }, 3).SelectMany(b => b))
			{
				using (NamedPipeClientStream pipe = Connect())
				{
					PipeMessage.ReadAsync<Hello>(pipe, 1000, CancellationToken.None).Wait();
					pipe.Write(bad, 0, bad.Length);
				}
			}
			Assert.AreEqual(6, Client().GetDrives().Count);
		}

		private NamedPipeClientStream Connect()
		{
			var pipe = new NamedPipeClientStream(".", _pipeName, PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
			pipe.Connect(5000);
			return pipe;
		}

		[TestMethod]
		public void OrdinaryUsersCanConnectButNotAddPipes()
		{
			List<PipeAccessRule> rules = PipeServer.GetSecurity().GetAccessRules(true, false, typeof(SecurityIdentifier)).Cast<PipeAccessRule>().ToList();
			PipeAccessRule everyone = rules.Single(r => r.IdentityReference.Value == "S-1-5-4");
			Assert.AreEqual((PipeAccessRights)0, everyone.PipeAccessRights & PipeAccessRights.CreateNewInstance);
			Assert.AreEqual(AccessControlType.Deny, rules.Single(r => r.IdentityReference.Value == "S-1-5-2").AccessControlType);

			// This account made the server's pipe, so check that the rule for other users is enough by itself.
			var security = new PipeSecurity();
			security.AddAccessRule(everyone);
			string name = _pipeName + " users";
			using (var server = new NamedPipeServerStream(name, PipeDirection.InOut, 2, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, security))
			using (var client = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Identification))
			{
				client.Connect(5000);
				Assert.IsTrue(client.IsConnected);
				Assert.ThrowsException<UnauthorizedAccessException>(() => new NamedPipeServerStream(name, PipeDirection.InOut, 2, PipeTransmissionMode.Byte,
					PipeOptions.Asynchronous, 0, 0, security).Dispose());
			}
		}

		[TestMethod]
		public void OnlyTheInstalledAppIsOurs()
		{
			string here = typeof(PipeServer).Assembly.Location;
			string folder = Path.GetDirectoryName(here);
			Assert.IsTrue(Caller.IsOurApp(Path.Combine(folder, "BITLOCKER.exe"), here));
			Assert.IsFalse(Caller.IsOurApp(Path.Combine(folder, "other.exe"), here));
			Assert.IsFalse(Caller.IsOurApp(Path.Combine(Path.GetDirectoryName(folder), "Bitlocker.exe"), here));
			Assert.IsFalse(Caller.IsOurApp(ThisProcess), "the test runner isn't the app");
		}

		[TestMethod]
		public void ManualSetupCopiesEveryFile()
		{
			string from = Path.GetDirectoryName(typeof(PipeServer).Assembly.Location);
			string to = Path.Combine(ProtectedFolder.Path, "installed");
			Setup.CopyFiles(from, to);
			CollectionAssert.IsSubsetOf(new[] { "BDEWrapper.dll", "bitlocker.lib.dll", "Bitlocker.exe", "BitlockerService.exe" },
				Directory.GetFiles(to).Select(Path.GetFileName).ToList());
			Assert.ThrowsException<FileNotFoundException>(() => Setup.CopyFiles(ProtectedFolder.Path, to));
		}

		[TestMethod]
		public void TheAppChoosesHowToRun()
		{
			LaunchMode Choose(int? service, bool installed = false, bool admin = false, bool standalone = false, bool canInstall = true) =>
				Launcher.Choose(service, installed, admin, standalone, canInstall);
			Assert.AreEqual(LaunchMode.UseService, Choose(5, installed: true));
			Assert.AreEqual(LaunchMode.UseService, Choose(5, installed: true, admin: true));
			Assert.AreEqual(LaunchMode.AskToStartService, Choose(0, installed: true));
			Assert.AreEqual(LaunchMode.AskToReplaceInstalled, Choose(5));
			Assert.AreEqual(LaunchMode.AskToReplaceInstalled, Choose(5, admin: true));
			Assert.AreEqual(LaunchMode.AskWhichMode, Choose(null));
			Assert.AreEqual(LaunchMode.StandaloneNeedsAdministrator, Choose(null, canInstall: false));
			Assert.AreEqual(LaunchMode.StandaloneNeedsAdministrator, Choose(null, installed: true, standalone: true));
			Assert.AreEqual(LaunchMode.Standalone, Choose(null, admin: true));
		}
	}
}
