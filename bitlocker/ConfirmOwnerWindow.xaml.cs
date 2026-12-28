using System.Security;
using System.Windows;
using Drive = BitLocker.Lib.DriveDetails;
using BitLocker.Lib;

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
			textIntro.Text = Strings.Get(drive.HasPasswordOrAppPassword ? "OwnerIntro_Password" : "OwnerIntro_Key", drive.Name);
			labelProof.Content = DescribeProof(drive);
		}

		public SecureString Proof => textProof.SecurePassword;

		internal static string DescribeProof(Drive drive)
		{
			if (!drive.HasPasswordOrAppPassword)
				return Strings.Get("ProofLabel_Key", drive.RecoveryKeyID);
			return drive.HasRecoveryKey ? Strings.Get("ProofLabel_PasswordOrKey", drive.RecoveryKeyID) : Strings.Get("ProofLabel_Password");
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
