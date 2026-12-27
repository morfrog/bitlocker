using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using BDEWrapper;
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
				string actual = string.Join(" ", new[] { w.Window.buttonUnlock, w.Window.buttonLock, w.Window.buttonSetPassword,
					w.Window.buttonDisableAutoUnlock }.Select(b => b.IsEnabled));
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
			FailReads = true;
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
			w.Click(w.Window.buttonDisableAutoUnlock);
			CollectionAssert.AreEqual(new[] { "confirm Q: R:" }, w.Asked, "S has no other way in, so should be left out");
			AssertLog();

			w.Confirm = true;
			w.Click(w.Window.buttonDisableAutoUnlock);
			AssertLog("Q: auto-unlock off", "R: auto-unlock off");
			StringAssert.EndsWith(w.Message, "(S:)");
			Assert.IsTrue(S.AutoUnlock);
		});

		[TestMethod]
		public void AutoUnlockOffersToSetAPasswordFirst() => Run(w =>
		{
			w.Confirm = true;
			w.Select("R:");
			w.Click(w.Window.buttonDisableAutoUnlock);
			AssertLog();

			w.Answer = MessageBoxResult.Yes;
			w.Click(w.Window.buttonDisableAutoUnlock);
			AssertLog();

			w.NewPassword = "new password";
			R.SetPassphraseResult = OperationResults.FVE_E_POLICY_PASSPHRASE_TOO_SIMPLE;
			w.Click(w.Window.buttonDisableAutoUnlock);
			AssertLog();

			R.SetPassphraseResult = OperationResults.S_OK;
			w.Click(w.Window.buttonDisableAutoUnlock);
			WindowDriver.WaitUntil(() => !R.AutoUnlock && w.Window.buttonRefresh.IsEnabled);
			AssertLog("R: set new password", "R: auto-unlock off");
		});

		[TestMethod]
		public void WindowsHomeIsNotOfferedPasswords()
		{
			Lib.EditionCanAddPasswords = false;
			Run(w =>
			{
				w.Select("R:");
				Assert.IsFalse(w.Window.buttonSetPassword.IsEnabled);
				StringAssert.Contains((string)w.Window.buttonSetPassword.ToolTip, "Windows Home");
				w.Click(w.Window.buttonDisableAutoUnlock);
				CollectionAssert.AreEqual(new[] { "confirm R:" }, w.Asked);
			});
		}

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
