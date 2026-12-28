using System.Security;
using System.Windows;
using Drive = BitLocker.Lib.DriveDetails;

namespace Bitlocker
{
	/// <summary>
	/// Asks for a drive's password or recovery key before a change that makes the drive easier to open. The service checks it.
	/// </summary>
	public partial class ConfirmOwnerWindow : Window
	{
		public ConfirmOwnerWindow(Drive drive)
		{
			InitializeComponent();
			textIntro.Text = $"{drive.Name} will stay open after Windows starts, for anyone using this PC. To show that it's your drive, enter its "
				+ (drive.HasPasswordOrAppPassword ? "password or recovery key." : "recovery key.");
			labelProof.Content = DescribeProof(drive);
		}

		public SecureString Proof => textProof.SecurePassword;

		internal static string DescribeProof(Drive drive)
		{
			string id = drive.HasRecoveryKey ? $" (key ID {drive.RecoveryKeyID})" : "";
			return drive.HasPasswordOrAppPassword ? $"_Current password or recovery key{id}:" : $"_Recovery key{id}:";
		}

		private void Window_Loaded(object sender, RoutedEventArgs e)
		{
			textProof.FocusInput();
		}

		private void ButtonOK_Click(object sender, RoutedEventArgs e)
		{
			if (textProof.SecurePassword.Length == 0)
				textProof.FocusInput();
			else
				DialogResult = true;
		}
	}
}
