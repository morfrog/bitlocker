using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;
using BitLocker.Lib;
using Drive = BitLocker.Lib.DriveDetails;

namespace Bitlocker
{
	/// <summary>
	/// Warns about turning off auto-unlock, and makes the user type a phrase so it can't be clicked through.
	/// </summary>
	public partial class DisableAutoUnlockWindow : Window
	{
		private readonly string _phrase;

		// Replaced in tests, so they don't open a browser.
		internal Action<Uri> _openLink = WebLink.Open;

		/// <param name="drives">Drives that each have a password, a recovery key or both.</param>
		/// <param name="autostart">If this app has to do the locking, what makes it run at startup. Null if the service does it.</param>
		public DisableAutoUnlockWindow(List<Drive> drives, IAutostart autostart)
		{
			InitializeComponent();

			_phrase = drives.Count == 1 ? DescribeDrive(drives[0]) : DescribeDrives(drives);
			labelConfirm.Content = Strings.Get("ToContinue", _phrase);
			if (!BitLocker.Lib.Bitlocker.EditionCanDisableAutoUnlock)
			{
				string names = Strings.List(drives.Select(d => d.Name));
				textStartup.Text = Strings.Join(
					Strings.Get(autostart == null ? "ServiceWillLock" : "AppWillLock", names),
					autostart?.AsksForRights == true ? Strings.Get("WillAskForRights") : "",
					autostart != null ? Strings.Get("OthersFirst") : "",
					Strings.Get("OpenBriefly"));
				textStartup.Visibility = Visibility.Visible;
			}
			if (!drives.Any(d => d.HasRecoveryKey))
				textBackup.Visibility = Visibility.Collapsed;
		}

		/// <summary>Fills in the warning for one drive, and returns the phrase to type.</summary>
		private string DescribeDrive(Drive drive)
		{
			string key = GetKeyKind(drive);
			textWarning.Text = Strings.Get("TurnOff_" + key, drive.Name) + "\n\n" + Strings.Join(
				drive.HasPassword ? "" : Strings.Get(drive.HasAppPassword ? "AppPasswordNote" : "NoPasswordNote"),
				Strings.Get("Lose_" + (key == "App" ? "Key" : key)));

			if (drive.HasRecoveryKey)
			{
				runBackup.Text = drive.RecoveryKeyBackedUp.HasValue
					? Strings.Get("KeySaved", Strings.FormatDate(drive.RecoveryKeyBackedUp.Value))
					: Strings.Get("KeyNotSaved");
				runKeyID.Text = Strings.Get("LookForKey", drive.RecoveryKeyID);
			}
			return Strings.Get(drive.HasRecoveryKey ? "PhraseKey" : "PhrasePassword");
		}

		/// <summary>Fills in the warning for several drives, and returns the phrase to type.</summary>
		private string DescribeDrives(List<Drive> drives)
		{
			textWarning.Text = Strings.Get("TurnOff_Many", Strings.List(drives.Select(d => d.Name)));
			textDrives.Text = string.Join("\n", drives.Select(d =>
			{
				string opens = Strings.Get("Opens_" + GetKeyKind(d));
				return !d.HasRecoveryKey ? Strings.Get("DriveKey", d.Name, opens)
					: d.RecoveryKeyBackedUp.HasValue ? Strings.Get("DriveKeySaved", d.Name, opens, d.RecoveryKeyID, Strings.FormatDate(d.RecoveryKeyBackedUp.Value))
					: Strings.Get("DriveKeyNotSaved", d.Name, opens, d.RecoveryKeyID);
			}));
			scrollDrives.Visibility = Visibility.Visible;

			runBackup.Text = Strings.Get("CheckKeys");
			runKeyID.Text = Strings.Get("LookForKeys");
			return Strings.Get("PhraseKeys");
		}

		/// <summary>What opens the drive. Part of the names of the messages about it.</summary>
		private static string GetKeyKind(Drive drive) => drive.HasAppPassword ? "App"
			: drive.HasPassword && drive.HasRecoveryKey ? "PasswordOrKey"
			: drive.HasPassword ? "Password"
			: "Key";

		private void TextConfirm_TextChanged(object sender, TextChangedEventArgs e)
		{
			// Not everyone has a keyboard with the right accents.
			buttonTurnOff.IsEnabled = string.Compare(textConfirm.Text.Trim(), _phrase, CultureInfo.CurrentCulture,
				CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreWidth) == 0;
		}

		private void ButtonTurnOff_Click(object sender, RoutedEventArgs e)
		{
			DialogResult = true;
		}

		private void LinkAccount_RequestNavigate(object sender, RequestNavigateEventArgs e)
		{
			_openLink(e.Uri);
			e.Handled = true;
		}
	}
}
