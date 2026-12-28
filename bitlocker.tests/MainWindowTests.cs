using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using BDEWrapper;
using BitLocker.Lib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Lib = BitLocker.Lib.Bitlocker;

namespace Bitlocker.Tests
{
	[TestClass]
	public class MainWindowTests : TestDrives
	{
		// What the box should hold while it stands in for SharedPassword.
		private const string Fake = "password123";

		private static void Run(Action<WindowDriver> test) => WindowDriver.Run(test);

		[TestMethod]
		public void TheFakeRepeatsToTheRightLength()
		{
			Assert.AreEqual("password", MainWindow.MakeFake(8));
			Assert.AreEqual("password1234", MainWindow.MakeFake(12));
			Assert.AreEqual("password1234password1234p", MainWindow.MakeFake(25));
		}

		[TestMethod]
		public void AFailedUnlockKeepsThePasswordAndEye() => Run(w =>
		{
			Assert.AreEqual("E:", w.Selected, "the first locked drive should be selected");
			w.Window.buttonReveal.IsChecked = true;
			w.Unlock("wrong");
			Assert.AreEqual("That password is incorrect.", w.Message);
			Assert.AreEqual("wrong", w.Password);
			Assert.AreEqual("wrong", w.Window.textRevealed.Text);
		});

		[TestMethod]
		public void ErrorsHaveARedBackground() => Run(w =>
		{
			void Expect(bool red, string when) =>
				Assert.AreEqual(red ? "#FFFFDCDC" : "#00FFFFFF", ((SolidColorBrush)w.Window.textMessage.Background).Color.ToString(), when);
			Expect(false, "at the start");
			w.Unlock("wrong");
			Expect(true, "after a failure");
			w.Select("E:", "G:");
			Expect(false, "once the message is cleared");
			w.Unlock(SharedPassword);
			Expect(true, "when only some drives fail");
			w.Click(w.Window.buttonRefresh);
			Expect(false, "after a refresh");
			w.Unlock(OtherPassword);
			Assert.AreEqual("G: is unlocked.", w.Message);
			Expect(false, "after a success");
		});

		[TestMethod]
		public void MessagesCanBeCopied() => Run(w =>
		{
			w.Unlock("wrong");
			w.Window.textMessage.SelectAll();
			Assert.AreEqual("That password is incorrect.", w.Window.textMessage.SelectedText);
			Assert.IsTrue(ApplicationCommands.Copy.CanExecute(null, w.Window.textMessage));
			Assert.IsTrue(w.Window.textMessage.IsReadOnly);
		});

		[TestMethod]
		public void AWorkingPasswordIsReplacedByAFakeAndReused() => Run(w =>
		{
			w.Window.buttonReveal.IsChecked = true;
			w.Unlock(SharedPassword);
			Assert.AreEqual("E: is unlocked.", w.Message);
			Assert.AreEqual(Fake, w.Password);
			Assert.IsFalse(w.Window.buttonReveal.IsChecked.Value);
			Assert.AreEqual("", w.Window.textRevealed.Text);

			w.Select("F:");
			w.Click(w.Window.buttonUnlock);
			AssertLog($"E: password {SharedPassword}", $"F: password {SharedPassword}");
			Assert.AreEqual(Fake, w.Password);
		});

		[TestMethod]
		public void FocusOrTheEyeBringsTheRealPasswordBack() => Run(w =>
		{
			w.Unlock(SharedPassword);
			w.FocusPassword();
			Assert.AreEqual(SharedPassword, w.Password);
			w.Type("1");
			Assert.AreEqual(SharedPassword + "1", w.Password, "typing should carry on from the end");

			w.Select("F:");
			w.Unlock(SharedPassword);
			w.Window.buttonReveal.IsChecked = true;
			Assert.AreEqual(SharedPassword, w.Window.textRevealed.Text);
		});

		[TestMethod]
		public void AnIdlePasswordIsReplacedWithoutMovingTheCaret() => Run(w =>
		{
			Assert.AreEqual(TimeSpan.FromSeconds(5), w.Window._idleTimer.Interval);
			w.Window._idleTimer.Interval = TimeSpan.FromMilliseconds(100);
			w.Unlock(SharedPassword);
			w.FocusPassword();
			PasswordBoxSelection.Set(w.Window.textPassword, 3, 0);
			WindowDriver.WaitUntil(() => w.Password == Fake);
			w.Type("Z");
			Assert.AreEqual("shaZred pass", w.Password);

			EditingCommands.Backspace.Execute(null, w.Window.textPassword);
			WindowDriver.WaitUntil(() => w.Password == Fake);
			w.Window.buttonReveal.IsChecked = true;
			Assert.AreEqual(SharedPassword, w.Window.textRevealed.Text);
			WindowDriver.WaitUntil(() => w.Password == Fake && w.Window.textRevealed.Text == "");
		});

		[TestMethod]
		public void AnUnprovenPasswordIsLeftAloneWhenIdle() => Run(w =>
		{
			w.Window._idleTimer.Interval = TimeSpan.FromMilliseconds(50);
			w.Password = "not tried yet";
			WindowDriver.WaitUntil(() => !w.Window._idleTimer.IsEnabled);
			Assert.AreEqual("not tried yet", w.Password);
		});

		[TestMethod]
		public void APasswordForOneLockedDriveIsNotCarriedToAnother() => Run(w =>
		{
			w.Password = "for E";
			w.Select("G:");
			Assert.AreEqual("", w.Password);

			// Text typed while an unlocked drive is selected is for whichever is picked next.
			w.Select("Q:");
			w.Password = "for the next one";
			w.Select("G:");
			Assert.AreEqual("for the next one", w.Password);
		});

		[TestMethod]
		public void UnlockTriesEveryLockedDriveSelected() => Run(w =>
		{
			w.Select("E:", "F:", "G:", "Q:");
			w.Unlock(SharedPassword);
			AssertLog($"E: password {SharedPassword}", $"F: password {SharedPassword}", $"G: password {SharedPassword}");
			Assert.AreEqual("E:, F: are unlocked.\nThat password is incorrect. (G:)", w.Message);
			Assert.AreEqual("E: F: G: Q:", w.Selected);
			Assert.AreEqual(Fake, w.Password);
		});

		[TestMethod]
		public void ButtonsFollowTheSelection() => Run(w =>
		{
			w.Password = "anything";
			void Expect(bool unlock, bool @lock, bool setPassword, bool autoUnlock, params string[] names)
			{
				w.Select(names);
				w.Password = "anything";
				string actual = string.Join(" ", new Control[] { w.Window.buttonUnlock, w.Window.buttonLock, w.Window.menuSetPassword,
					w.Window.menuDisableAutoUnlock }.Select(b => b.IsEnabled));
				Assert.AreEqual($"{unlock} {@lock} {setPassword} {autoUnlock}", actual, string.Join(" ", names));
			}
			Expect(false, false, false, false);
			Expect(true, false, false, false, "E:");
			Expect(false, true, false, true, "Q:");
			Expect(false, true, true, true, "R:");
			Expect(false, true, false, true, "Q:", "R:");
			Expect(true, true, false, true, "E:", "Q:");
		});

		[TestMethod]
		public void ArrowsOpenTheirMenus() => Run(w =>
		{
			foreach (var (arrow, items) in new[] { (w.Window.buttonLockMenu, new[] { w.Window.menuSetPassword, w.Window.menuDisableAutoUnlock }),
				(w.Window.buttonHelpMenu, new[] { w.Window.menuAbout }) })
			{
				CollectionAssert.AreEqual(items, arrow.ContextMenu.Items);
				w.Click(arrow);
				Assert.IsTrue(arrow.ContextMenu.IsOpen);
				WindowDriver.WaitUntil(() => !arrow.IsHitTestVisible);
				arrow.ContextMenu.IsOpen = false;
				WindowDriver.WaitUntil(() => arrow.IsHitTestVisible);
			}
			w.Select("E:");
			Assert.IsTrue(w.Window.buttonLockMenu.IsEnabled, "the menu shows what isn't possible");
		});

		[TestMethod]
		public void AboutShowsTheVersion() => Run(w =>
		{
			var opened = new List<string>();
			w.Window._showAbout = about =>
			{
				about._openLink = u => opened.Add(u.AbsoluteUri);
				Assert.AreEqual("Version " + typeof(MainWindow).Assembly.GetName().Version.ToString(3), about.textVersion.Text);
				StringAssert.StartsWith(about.textCopyright.Text, "Copyright");
				about.linkProject.DoClick();
				about.Close();
			};
			w.Click(w.Window.menuAbout);
			CollectionAssert.AreEqual(new[] { "https://github.com/morfrog/bitlocker" }, opened);
			foreach (System.Type other in new[] { typeof(Lib), typeof(BitlockerService.PipeServer) })
				Assert.AreEqual(typeof(MainWindow).Assembly.GetName().Version, other.Assembly.GetName().Version);
		});

		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void SetPasswordSaysWhyItIsNotPossible(bool home)
		{
			Lib.EditionCanAddPasswords = !home;
			G.Passphrase = null;
			var windows = new FakeDrive(System.Environment.GetEnvironmentVariable("SystemDrive")) { RecoveryKeyID = R.RecoveryKeyID, RecoveryKey = RecoveryKeyOfR };
			Lib.ReadDrives = () => new[] { S, R, Q, G, F, E, windows };
			Run(w =>
			{
				void Expect(bool enabled, string tip, params string[] names)
				{
					w.Select(names);
					Assert.AreEqual(enabled, w.Window.menuSetPassword.IsEnabled, string.Join(" ", names));
					StringAssert.StartsWith((string)w.Window.menuSetPassword.ToolTip ?? "", tip);
					if (tip == "")
						Assert.IsNull(w.Window.menuSetPassword.ToolTip);
				}
				Expect(false, "Select a drive first.");
				Expect(false, "Select one drive at a time.", "Q:", "R:");
				Expect(false, "This can't be set on the Windows drive", windows.DriveLetter);
				Expect(false, "Unlock the drive first.", "G:");
				Expect(false, "This drive already has a password", "E:");
				Expect(false, "This drive already has a password", "Q:");
				Expect(true, home ? "On Windows Home, the password works in this app only." : "", "R:");
				Expect(!home, home ? "On Windows Home, the drive needs a recovery key first." : "", "S:");
				Assert.IsTrue(System.Windows.Controls.ToolTipService.GetShowOnDisabled(w.Window.menuSetPassword));
			});
		}

		[TestMethod]
		public void LockSkipsWhatItCannotLock() => Run(w =>
		{
			R.InUse = true;
			w.Select("E:", "Q:", "R:");
			w.Click(w.Window.buttonLock);
			AssertLog("Q: lock");
			StringAssert.StartsWith(w.Message, "Q: is locked.\nThe drive is in use.");
			StringAssert.EndsWith(w.Message, "(R:)");
		});

		[TestMethod]
		public void AFailedReloadIsStillReportedAsUnlocked() => Run(w =>
		{
			w.Password = SharedPassword;
			// Only fails once the drive is open, as reading comes before unlocking too.
			Lib.ReadDrives = () => E.IsLocked ? new[] { E } : throw new UnauthorizedAccessException();
			w.Click(w.Window.buttonUnlock);
			StringAssert.StartsWith(w.Message, "E: is unlocked.\nAdministrator rights");
			Assert.AreEqual(Fake, w.Password);
		});

		[TestMethod]
		public void SelectLockedKeepsTheTypedPassword() => Run(w =>
		{
			w.Select("E:", "R:");
			w.Password = "typed";
			w.Window.SelectLockedDrives();
			Assert.AreEqual("E: F: G:", w.Selected);
			Assert.AreEqual("typed", w.Password);

			E.IsLocked = F.IsLocked = G.IsLocked = false;
			w.Click(w.Window.buttonRefresh);
			w.Select("R:");
			w.Window.SelectLockedDrives();
			Assert.AreEqual("R:", w.Selected, "with nothing locked, the selection should not change");
		});

		[TestMethod]
		public void AutoUnlockNeedsConfirming() => Run(w =>
		{
			w.Select("E:", "Q:", "R:", "S:");
			w.Click(w.Window.menuDisableAutoUnlock);
			CollectionAssert.AreEqual(new[] { "confirm Q: R:" }, w.Asked, "S has no other way in, so should be left out");
			AssertLog();

			w.Confirm = true;
			w.Click(w.Window.menuDisableAutoUnlock);
			AssertLog("Q: auto-unlock off", "R: auto-unlock off");
			StringAssert.EndsWith(w.Message, "(S:)");
			Assert.IsTrue(S.AutoUnlock);
		});

		[TestMethod]
		public void AutoUnlockOffersToSetAPasswordFirst() => Run(w =>
		{
			w.Confirm = true;
			w.Select("R:");
			w.Click(w.Window.menuDisableAutoUnlock);
			AssertLog();

			w.Answer = MessageBoxResult.Yes;
			w.Click(w.Window.menuDisableAutoUnlock);
			AssertLog();

			w.NewPassword = "new password";
			R.SetPassphraseResult = OperationResults.FVE_E_POLICY_PASSPHRASE_TOO_SIMPLE;
			w.Click(w.Window.menuDisableAutoUnlock);
			AssertLog();

			R.SetPassphraseResult = OperationResults.S_OK;
			w.Click(w.Window.menuDisableAutoUnlock);
			WindowDriver.WaitUntil(() => !R.AutoUnlock && w.Window.buttonRefresh.IsEnabled);
			AssertLog("R: set new password", "R: auto-unlock off");
		});

		[TestMethod]
		public void WindowsHomePasswordsWorkInThisApp()
		{
			// One for this app only has to be longer.
			const string Password = "shared by both";
			E.Passphrase = Password;
			Lib.EditionCanAddPasswords = false;
			Run(w =>
			{
				w.Select("S:");
				Assert.IsFalse(w.Window.menuSetPassword.IsEnabled, "no recovery key");

				w.Select("R:");
				w.NewPassword = Password;
				w.Click(w.Window.menuSetPassword);
				StringAssert.StartsWith(w.Message, "R: now has a password that works in this app only.");

				w.Confirm = true;
				R.DisableAutoUnlockResult = OperationResults.EditionNotSupported;
				w.Click(w.Window.menuDisableAutoUnlock);
				CollectionAssert.AreEqual(new[] { "confirm R:" }, w.Asked, "it has a password, so shouldn't offer to set one");
				StringAssert.StartsWith(w.Message, "R: is set to be locked by this app each time you sign in, because Windows Home can't");
				Assert.AreEqual("S_top locking at startup", w.Window.menuDisableAutoUnlock.Header);
				w.Select("Q:", "R:");
				Assert.AreEqual("_Turn off auto-unlock...", w.Window.menuDisableAutoUnlock.Header);
				w.Select("R:");
				w.Click(w.Window.menuDisableAutoUnlock);
				Assert.AreEqual(0, StartupLocks.Count);
				Assert.AreEqual(1, w.Asked.Count, "undoing it needs no warning");

				w.Click(w.Window.buttonLock);
				w.Select("E:", "R:");
				FakeDrive.Log.Clear();
				w.Unlock(Password);
				AssertLog($"E: password {Password}", $"R: key {RecoveryKeyOfR}");
				Assert.AreEqual(MainWindow.MakeFake(Password.Length), w.Password);
			});
		}

		[TestMethod]
		public void AFailedStartupLockIsReported()
		{
			StartupLocks[Q.DeviceID] = StartupLockState.Failed;
			Run(w =>
			{
				StringAssert.StartsWith(w.Message, "Q: couldn't be locked when Windows started");
				Assert.AreEqual("Error", w.Window.textMessage.Tag);
			});
			Q.IsLocked = true;
			WindowDriver.Run(() =>
			{
				var w = new WindowDriver(autostart: new FakeAutostart { IsOn = true });
				Assert.AreEqual("", w.Message, "it has been locked since");
				w.Window.Close();
			});
		}

		[TestMethod]
		public void AStandaloneAppRunsAtStartupToLockDrives()
		{
			Lib.EditionCanAddPasswords = false;
			Q.DisableAutoUnlockResult = R.DisableAutoUnlockResult = OperationResults.EditionNotSupported;
			Run(w =>
			{
				w.Confirm = true;
				w.Answer = MessageBoxResult.No;
				w.Select("Q:");
				w.Autostart.Error = "no";
				w.Click(w.Window.menuDisableAutoUnlock);
				StringAssert.Contains(w.Message, "no");
				Assert.AreEqual(0, StartupLocks.Count, "nothing would lock it");

				w.Autostart.Error = null;
				w.Click(w.Window.menuDisableAutoUnlock);
				Assert.IsTrue(w.Autostart.IsOn && w.Autostart.IsMinimised);
				StringAssert.Contains(w.Message, "Run at startup and Run minimised are now on in Settings");

				void Change(bool on, bool minimised)
				{
					w.Settings = s =>
					{
						s.checkStartup.IsChecked = on;
						s.checkMinimised.IsChecked = minimised;
						return true;
					};
					w.Asked.Clear();
					w.Click(w.Window.buttonSettings);
				}

				Change(on: true, minimised: false);
				Assert.IsTrue(w.Autostart.IsOn && !w.Autostart.IsMinimised);
				Assert.AreEqual("The app will run at startup.", w.Message);
				Assert.AreEqual(0, w.Asked.Count);

				Change(on: false, minimised: false);
				StringAssert.Contains(w.Asked.Single(), "needs to run at startup to lock Q:");
				Assert.IsTrue(w.Autostart.IsOn && StartupLocks.Count == 1, "the answer was no");
				w.Answer = MessageBoxResult.Yes;
				Change(on: false, minimised: false);
				Assert.IsFalse(w.Autostart.IsOn);
				Assert.AreEqual(0, StartupLocks.Count);
			});

			// Something else may have switched it off.
			StartupLocks[Q.DeviceID] = StartupLockState.On;
			Run(w => StringAssert.StartsWith(w.Message, "Q: won't be locked at startup until you turn on Run at startup"));
		}

		[TestMethod]
		public void TheServiceLocksDrivesWhateverTheSettings() => WindowDriver.Run(() =>
		{
			Lib.EditionCanAddPasswords = false;
			Q.DisableAutoUnlockResult = OperationResults.EditionNotSupported;
			var autostart = new FakeAutostart();
			var w = new WindowDriver(new MainWindow(new DriveService(needsProof: true), autostart)) { Confirm = true, Answer = MessageBoxResult.No };
			w.Select("Q:");
			w.Click(w.Window.menuDisableAutoUnlock);
			StringAssert.StartsWith(w.Message, "Q: is set to be locked each time Windows starts");
			Assert.IsFalse(autostart.IsOn, "the app isn't needed");
			w.Click(w.Window.buttonRefresh);
			Assert.AreEqual("", w.Message);

			w.Asked.Clear();
			foreach (bool on in new[] { true, false })
			{
				w.Settings = s =>
				{
					s.checkStartup.IsChecked = s.checkMinimised.IsChecked = on;
					return true;
				};
				w.Click(w.Window.buttonSettings);
				Assert.IsTrue(autostart.IsOn == on && autostart.IsMinimised == on);
			}
			Assert.AreEqual(0, w.Asked.Count);
			Assert.AreEqual(1, StartupLocks.Count);
			w.Window.Close();
		});

		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void DrivesAreLockedWhenRunMinimised(bool inUse) => WindowDriver.Run(() =>
		{
			StartupLocks[Q.DeviceID] = StartupLockState.On;
			var window = new MainWindow(new DriveService(), new FakeAutostart { IsOn = true }, () =>
			{
				if (inUse)
					StartupLocks[Q.DeviceID] = StartupLockState.Failed;
				else
					Q.IsLocked = true;
			}) { WindowState = WindowState.Minimized };
			var w = new WindowDriver(window);
			WindowDriver.WaitUntil(() => window.listDrives.Items.Count > 0);
			Assert.AreEqual(!inUse, Q.IsLocked);
			Assert.AreEqual(inUse ? WindowState.Normal : WindowState.Minimized, window.WindowState, "it should only appear for a problem");
			window.Close();
		});

		[TestMethod]
		public void TheServiceAsksWhoOwnsADrive() => WindowDriver.Run(() =>
		{
			Lib.EditionCanAddPasswords = false;
			var driver = new WindowDriver(new MainWindow(new DriveService(needsProof: true), new FakeAutostart())) { NewPassword = "a password for R" };
			driver.Select("R:");
			driver.Proofs.Enqueue("wrong");
			driver.Proofs.Enqueue(RecoveryKeyOfR);
			driver.Click(driver.Window.menuSetPassword);
			StringAssert.StartsWith(driver.Message, "R: now has a password");
			Assert.AreEqual(2, driver.PasswordErrors.Count, "a mistake can be corrected");
			StringAssert.StartsWith(driver.PasswordErrors[1], "Use this drive's 48-digit recovery key.");

			StartupLocks[Q.DeviceID] = StartupLocks[R.DeviceID] = StartupLockState.On;
			driver.Click(driver.Window.buttonRefresh);
			driver.Select("Q:", "R:");
			driver.Proofs.Enqueue(RecoveryKeyOfQ);
			driver.Click(driver.Window.menuDisableAutoUnlock);
			Assert.AreEqual(2, StartupLocks.Count, "cancelled at the second drive");
			CollectionAssert.AreEqual(new[] { "owner Q:", "owner R:" }, driver.Asked);

			driver.Proofs.Enqueue(RecoveryKeyOfQ);
			driver.Proofs.Enqueue("not the password");
			driver.Click(driver.Window.menuDisableAutoUnlock);
			StringAssert.StartsWith(driver.Message, "Q: is no longer locked");
			StringAssert.Contains(driver.Message, "incorrect");
			CollectionAssert.AreEqual(new[] { R.DeviceID }, StartupLocks.Keys);
			driver.Window.Close();
		});

		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void EnteringTheRecoveryKeyOffersToRemoveThePassword(bool service) => WindowDriver.Run(() =>
		{
			Lib.EditionCanAddPasswords = false;
			var driver = new WindowDriver(new MainWindow(new DriveService(service), new FakeAutostart()));
			driver.Select("R:");
			driver.NewPassword = RecoveryKeyOfR;
			driver.Proofs.Enqueue(RecoveryKeyOfR);
			driver.Click(driver.Window.menuSetPassword);
			StringAssert.StartsWith(driver.Message, "That looks like a recovery key", "there is no saved password to remove yet");
			Assert.AreEqual(0, driver.Asked.Count);
			Read(R).SetPassword("a password for R");
			driver.Click(driver.Window.buttonRefresh);

			driver.Answer = MessageBoxResult.No;
			driver.Click(driver.Window.menuSetPassword);
			StringAssert.Contains(driver.Asked.Single(), "Remove the password this app saved for R:?");
			Assert.IsTrue(Read(R).HasAppPassword);

			driver.Answer = MessageBoxResult.Yes;
			driver.NewPassword = RecoveryKeyOfQ;
			driver.Click(driver.Window.menuSetPassword);
			StringAssert.StartsWith(driver.Message, "That recovery key doesn't match");
			Assert.IsTrue(Read(R).HasAppPassword);

			driver.NewPassword = RecoveryKeyOfR.Replace("-", "");
			driver.Click(driver.Window.menuSetPassword);
			StringAssert.StartsWith(driver.Message, "R: no longer has a password in this app");
			Assert.AreEqual("No", Read(R).HasPasswordText);
			Assert.AreEqual(0, System.IO.Directory.GetFiles(ProtectedFolder.Path).Length);
			driver.Window.Close();
		});

		[TestMethod]
		public void ColumnsSort() => Run(w =>
		{
			Assert.AreEqual("E: F: G: Q: R: S:", w.Listed);
			w.Select("F:", "Q:");
			w.ClickHeader("Drive");
			Assert.AreEqual("S: R: Q: G: F: E:", w.Listed);
			Assert.AreEqual("F: Q:", w.Selected);
			w.ClickHeader("Size");
			Assert.AreEqual("S: G: F: R: E: Q:", w.Listed, "by size rather than text, then by drive");
			Assert.IsNull(w.Column("Drive").Sort);
			Assert.AreEqual(ListSortDirection.Ascending, w.Column("Size").Sort);
			w.Click(w.Window.buttonRefresh);
			Assert.AreEqual("S: G: F: R: E: Q:", w.Listed);
		});

		[TestMethod]
		public void FiltersCombineAndDeselectHiddenDrives() => Run(w =>
		{
			w.Window.listDrives.SelectAll();
			w.ToggleFilter("Status", "Locked");
			Assert.AreEqual("E: F: G:", w.Listed);
			Assert.AreEqual("E: F: G:", w.Selected);
			w.ToggleFilter("Size", "60 GB");
			Assert.AreEqual("F:", w.Listed);
			w.ToggleFilter("Size", "60 GB");

			w.Window.listDrives.SelectAll();
			w.Unlock(SharedPassword);
			Assert.AreEqual("G:", w.Listed, "unlocked drives should leave the list");
			w.Unlock(OtherPassword);
			Assert.AreEqual("", w.Listed);
			Assert.IsTrue(w.FilterMenu("Status").Single(i => (string)i.Header == "Locked").IsChecked);
			w.ToggleFilter("Status", "_Clear filter");
			Assert.AreEqual("E: F: G: Q: R: S:", w.Listed);
		});
	}
}
