using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Threading;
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
			var dialog = new DisableAutoUnlockWindow(new List<BitLocker.Lib.Bitlocker.Drive> { Read(Q) }) { _openLink = u => opened.Add(u.AbsoluteUri) };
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
			var dialog = new DisableAutoUnlockWindow(new List<BitLocker.Lib.Bitlocker.Drive> { Read(Q), Read(R) });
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
		public void NewPasswordsMustMatch() => WindowDriver.Run(() =>
		{
			var dialog = new SetPasswordWindow("Q:");
			bool? result = Show(dialog, () =>
			{
				dialog.textNew.textHidden.Password = dialog.textAgain.textHidden.Password = "short77";
				Click(dialog.buttonSet);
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
			Assert.AreEqual("long enough", new NetworkCredential("", dialog.Password).Password);
		});
	}
}
