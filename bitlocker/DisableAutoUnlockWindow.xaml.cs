using System;
using System.Collections.Generic;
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
			labelConfirm.Content = $"To continue, type: {_phrase}";
			if (!BitLocker.Lib.Bitlocker.EditionCanDisableAutoUnlock)
			{
				string names = string.Join(", ", drives.Select(d => d.Name));
				textStartup.Text = "Windows Home can't turn off auto-unlock. Instead, " + (autostart == null
						? $"the BitLocker Manager service will lock {names} each time Windows starts or someone signs in. "
						: $"this app will lock {names} each time you sign in. To do that, it will turn on Run at startup and Run minimised in Settings. " +
							(autostart.AsksForRights ? "Windows will ask for administrator rights each time. " : "") +
							"If someone else signs in first, they can open what's on it. ") +
					"Windows opens drives for a few seconds first, and a drive stays open if a program is already using it.";
				textStartup.Visibility = Visibility.Visible;
			}
			if (!drives.Any(d => d.HasRecoveryKey))
				textBackup.Visibility = Visibility.Collapsed;
		}

		/// <summary>Fills in the warning for one drive, and returns the phrase to type.</summary>
		private string DescribeDrive(Drive drive)
		{
			string key = DescribeKey(drive);
			textWarning.Text = $"{drive.Name} will stay locked after Windows restarts until you enter its {key}. " +
				"Programs that use files on it may not work until then.\n\n" +
				(drive.HasPassword ? ""
					: drive.HasAppPassword ? "Its password works in this app only, so make sure you have the recovery key as well. "
					: "It has no password, so the recovery key is the only way in. ") +
				$"If you don't have the {(drive.HasAppPassword ? "recovery key" : key)}, you will lose access to everything on the drive.";

			if (drive.HasRecoveryKey)
			{
				runBackup.Text = drive.RecoveryKeyBackedUp.HasValue
					? $"Windows saved its recovery key to a Microsoft account on {drive.RecoveryKeyBackedUp:d MMMM yyyy}. Check it's still there:"
					: "Windows has no record of saving its recovery key to a Microsoft account. Check whether it's there:";
				runKeyID.Text = $"and look for key ID {drive.RecoveryKeyID}.";
			}
			return drive.HasRecoveryKey ? "I have the key" : "I have the password";
		}

		/// <summary>Fills in the warning for several drives, and returns the phrase to type.</summary>
		private string DescribeDrives(List<Drive> drives)
		{
			textWarning.Text = $"{string.Join(", ", drives.Select(d => d.Name))} will stay locked after Windows restarts until you unlock them. " +
				"Programs that use files on them may not work until then.\n\n" +
				"Each drive has its own key. You will lose access to everything on any drive you don't have the key for:";
			textDrives.Text = string.Join("\n", drives.Select(d => $"{d.Name} {DescribeKey(d)}" + (!d.HasRecoveryKey ? ""
				: $" (key ID {d.RecoveryKeyID}, " + (d.RecoveryKeyBackedUp.HasValue
					? $"saved to a Microsoft account on {d.RecoveryKeyBackedUp:d MMMM yyyy})"
					: "no record of being saved to a Microsoft account)"))));
			scrollDrives.Visibility = Visibility.Visible;

			runBackup.Text = "Check the recovery keys are there:";
			runKeyID.Text = "and look for each key ID.";
			return "I have all the keys";
		}

		private static string DescribeKey(Drive drive)
		{
			return drive.HasAppPassword ? "password in this app, or its recovery key"
				: drive.HasPassword && drive.HasRecoveryKey ? "password or recovery key"
				: drive.HasPassword ? "password"
				: "48-digit recovery key";
		}

		private void TextConfirm_TextChanged(object sender, TextChangedEventArgs e)
		{
			buttonTurnOff.IsEnabled = string.Equals(textConfirm.Text.Trim(), _phrase, StringComparison.OrdinalIgnoreCase);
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
