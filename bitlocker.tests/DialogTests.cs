using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Threading;
using BitLocker.Lib;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bitlocker.Tests
{
	[TestClass]
	public class DialogTests : TestDrives
	{
		private static string TextOf(TextBlock block) => new TextRange(block.ContentStart, block.ContentEnd).Text;

		private static void Click(ButtonBase button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));

		/// <summary>Opens a dialog, runs the steps while it is open, and returns its result.</summary>
		private static bool? Show(Window dialog, Action steps)
		{
			Exception error = null;
			dialog.WindowStartupLocation = WindowStartupLocation.Manual;
			dialog.Left = -5000;
			dialog.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
			{
				try
				{
					steps();
				}
				catch (Exception ex)
				{
					error = ex;
				}
				if (dialog.DialogResult == null)
					dialog.Close();
			}));
			bool? result = dialog.ShowDialog();
			if (error != null)
				throw new AssertFailedException(error.Message, error);
			return result;
		}

		[TestMethod]
		public void TurningOffAutoUnlockNeedsThePhrase() => WindowDriver.Run(() =>
		{
			var opened = new List<string>();
			var dialog = new DisableAutoUnlockWindow(new List<DriveDetails> { Read(Q) }, null) { _openLink = u => opened.Add(u.AbsoluteUri) };
			bool? result = Show(dialog, () =>
			{
				string backup = TextOf(dialog.textBackup);
				StringAssert.Contains(backup, "AAAA1111");
				StringAssert.Contains(backup, new DateTime(2026, 12, 26).ToString("d MMMM yyyy"));

				foreach (string text in new[] { "", "yes", "I have the ke" })
				{
					dialog.textConfirm.Text = text;
					Assert.IsFalse(dialog.buttonTurnOff.IsEnabled, text);
				}
				dialog.linkAccount.DoClick();
				CollectionAssert.AreEqual(new[] { "https://account.microsoft.com/devices/recoverykey" }, opened);

				dialog.textConfirm.Text = " i have the KEY ";
				Assert.IsTrue(dialog.buttonTurnOff.IsEnabled);
				Click(dialog.buttonTurnOff);
			});
			Assert.AreEqual(true, result);
		});

		[TestMethod]
		public void SeveralDrivesListEachKey() => WindowDriver.Run(() =>
		{
			var dialog = new DisableAutoUnlockWindow(new List<DriveDetails> { Read(Q), Read(R) }, null);
			bool? result = Show(dialog, () =>
			{
				string[] lines = dialog.textDrives.Text.Split('\n');
				StringAssert.StartsWith(lines[0], "Q: password or recovery key (key ID AAAA1111, saved");
				StringAssert.StartsWith(lines[1], "R: 48-digit recovery key (key ID BBBB2222, no record");
				dialog.textConfirm.Text = "I have the key";
				Assert.IsFalse(dialog.buttonTurnOff.IsEnabled, "one drive's phrase should not be enough");
				dialog.textConfirm.Text = "I have all the keys";
				Assert.IsTrue(dialog.buttonTurnOff.IsEnabled);
			});
			Assert.AreNotEqual(true, result);
		});

		[TestMethod]
		public void PasswordsForThisAppAreExplained() => WindowDriver.Run(() =>
		{
			BitLocker.Lib.Bitlocker.EditionCanAddPasswords = false;
			var dialog = new SetPasswordWindow(Read(R));
			Show(dialog, () =>
			{
				StringAssert.Contains(dialog.textIntro.Text, "in this app, on this PC");
				StringAssert.Contains(dialog.textIntro.Text, "BBBB2222");
				dialog.textNew.textHidden.Password = dialog.textAgain.textHidden.Password = "11 letters.";
				Click(dialog.buttonSet);
				StringAssert.Contains(dialog.textError.Text, "12 characters");
			});

			Read(R).SetPassword("a password for the app");
			var warning = new DisableAutoUnlockWindow(new List<DriveDetails> { Read(R) }, null);
			StringAssert.Contains(warning.textWarning.Text, "works in this app only");
			StringAssert.Contains(warning.textStartup.Text, "service will lock R: each time Windows starts");
			Assert.IsFalse(warning.textStartup.Text.Contains("Settings"), "the service needs no settings");
			StringAssert.Contains(warning.textWarning.Text, "If you don't have the recovery key, you will lose");
			warning.Close();

			foreach (bool asks in new[] { false, true })
			{
				warning = new DisableAutoUnlockWindow(new List<DriveDetails> { Read(R) }, new FakeAutostart { AsksForRights = asks });
				StringAssert.Contains(warning.textStartup.Text, "this app will lock R: each time you sign in");
				StringAssert.Contains(warning.textStartup.Text, "turn on Run at startup and Run minimised in Settings");
				Assert.AreEqual(asks, warning.textStartup.Text.Contains("ask for administrator rights each time"));
				warning.Close();
			}
		});

		[TestMethod]
		public void MinimisedNeedsRunAtStartup() => WindowDriver.Run(() =>
		{
			var dialog = new SettingsWindow(runAtStartup: false, runMinimised: false);
			bool? result = Show(dialog, () =>
			{
				Assert.AreEqual("_Run at startup", dialog.checkStartup.Content);
				Assert.IsFalse(dialog.checkMinimised.IsEnabled);
				dialog.checkStartup.IsChecked = true;
				Assert.IsTrue(dialog.checkMinimised.IsEnabled);
				dialog.checkMinimised.IsChecked = true;
				Assert.IsTrue(dialog.RunMinimised);
				dialog.checkStartup.IsChecked = false;
				Assert.IsFalse(dialog.RunMinimised);
				Click(dialog.buttonOK);
			});
			Assert.AreEqual(true, result);
		});

		[TestMethod]
		public void OpeningItAgainShowsTheFirstWindow() => WindowDriver.Run(() =>
		{
			string name = SingleInstance.GetName("test " + Guid.NewGuid());
			Assert.IsFalse(SingleInstance.IsRunning(name, show: true));
			var window = new Window { Left = -5000, WindowStartupLocation = WindowStartupLocation.Manual, ShowInTaskbar = false,
				ShowActivated = false, WindowState = WindowState.Minimized };
			SingleInstance.Claim(name).Watch(window);
			window.Show();
			Assert.IsNull(SingleInstance.Claim(name), "two started together");

			Assert.IsTrue(SingleInstance.IsRunning(name, show: false));
			System.Threading.Thread.Sleep(100);
			WindowDriver.Pump();
			Assert.AreEqual(WindowState.Minimized, window.WindowState, "not at startup");
			for (int i = 0; i < 2; i++)
			{
				window.WindowState = WindowState.Minimized;
				Assert.IsTrue(SingleInstance.IsRunning(name, show: true));
				WindowDriver.WaitUntil(() => window.WindowState == WindowState.Normal);
			}
			window.Close();
			Assert.IsFalse(SingleInstance.IsRunning(name, show: true));
		});

		[TestMethod]
		public void CrashesAreExplained()
		{
			string text = App.DescribeCrash(new InvalidOperationException("Something odd."));
			StringAssert.Contains(text, "InvalidOperationException: Something odd.");
			App.DescribeCrash("not an exception");
		}

		[TestMethod]
		public void NewPasswordsMustMatch() => WindowDriver.Run(() =>
		{
			var dialog = new SetPasswordWindow(Read(Q));
			bool? result = Show(dialog, () =>
			{
				Assert.AreEqual(System.Windows.Media.Brushes.Transparent.Color, ((System.Windows.Media.SolidColorBrush)dialog.textError.Background).Color);
				dialog.textNew.textHidden.Password = dialog.textAgain.textHidden.Password = "short77";
				Click(dialog.buttonSet);
				Assert.AreEqual("#FFFFDCDC", dialog.textError.Background.ToString());
				StringAssert.Contains(dialog.textError.Text, "8 characters");

				dialog.textNew.textHidden.Password = "long enough";
				dialog.textAgain.buttonReveal.IsChecked = true;
				dialog.textAgain.textShown.Text = "long enougH";
				Assert.AreEqual("", dialog.textNew.textShown.Text, "each eye should only show its own box");
				Click(dialog.buttonSet);
				StringAssert.Contains(dialog.textError.Text, "don't match");
				Assert.AreEqual("long enough", dialog.textNew.Password);
				Assert.AreEqual("long enougH", dialog.textAgain.Password, "the text should be kept");
				Assert.AreEqual("long enougH", dialog.textAgain.textShown.SelectedText);

				dialog.textAgain.textShown.Text = "long enough";
				Click(dialog.buttonSet);
			});
			Assert.AreEqual(true, result);
			Assert.AreEqual("long enough", new NetworkCredential("", dialog.Entered.Password).Password);
		});

		[TestMethod]
		public void ProofIsAskedForAndKept() => WindowDriver.Run(() =>
		{
			var dialog = new SetPasswordWindow(Read(R), needsProof: true);
			Assert.AreEqual("_Recovery key (key ID BBBB2222):", dialog.labelProof.Content);
			dialog.ShowError(new NewPassword { Password = new NetworkCredential("", "long enough").SecurePassword,
				Proof = new NetworkCredential("", "mistyped").SecurePassword }, "It didn't match.");
			bool? result = Show(dialog, () =>
			{
				Assert.AreEqual("It didn't match.", dialog.textError.Text);
				Assert.AreEqual("mistyped", dialog.textProof.Password);
				Assert.AreEqual("long enough", dialog.textAgain.Password);
				dialog.textProof.textHidden.Password = "";
				Click(dialog.buttonSet);
				Assert.AreEqual("Enter the recovery key.", dialog.textError.Text);
				dialog.textProof.textHidden.Password = RecoveryKeyOfR;
				Click(dialog.buttonSet);
			});
			Assert.AreEqual(true, result);
			Assert.AreEqual(RecoveryKeyOfR, new NetworkCredential("", dialog.Entered.Proof).Password);
			Assert.AreEqual(Visibility.Collapsed, new SetPasswordWindow(Read(R)).panelProof.Visibility);

			var owner = new ConfirmOwnerWindow(Read(Q));
			StringAssert.StartsWith((string)owner.labelProof.Content, "_Current password or recovery key (key ID");
			result = Show(owner, () =>
			{
				Click(owner.buttonOK);
				Assert.IsNull(owner.DialogResult, "nothing was entered");
				owner.textProof.textHidden.Password = "q password";
				Click(owner.buttonOK);
			});
			Assert.AreEqual(true, result);
			Assert.AreEqual("q password", new NetworkCredential("", owner.Proof).Password);
		});
	}
}
