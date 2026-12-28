using System.Security;
using System.Windows;
using Drive = BitLocker.Lib.DriveDetails;
using BitLocker.Lib;

namespace Bitlocker
{
	/// <summary>
	/// Asks for a new drive password, typed twice.
	/// </summary>
	public partial class SetPasswordWindow : Window
	{
		private readonly int _minimumLength;

		private readonly bool _needsProof;
		private readonly bool _hasPassword;

		/// <param name="needsProof">Whether to ask for the current password or recovery key as well.</param>
		public SetPasswordWindow(Drive drive, bool needsProof = false)
		{
			InitializeComponent();
			_needsProof = needsProof;
			_hasPassword = drive.HasPasswordOrAppPassword;
			if (needsProof)
			{
				panelProof.Visibility = Visibility.Visible;
				labelProof.Content = DescribeProof(drive);
			}
			_minimumLength = drive.MinimumPasswordLength;
			labelNew.Content = Strings.Get("NewPasswordLabel", _minimumLength);
			textIntro.Text = BitLocker.Lib.Bitlocker.EditionCanAddPasswords
				? Strings.Get("SetPasswordIntro", drive.Name)
				: Strings.Get("SetAppPasswordIntro", drive.Name, drive.RecoveryKeyID);
		}

		private static string DescribeProof(Drive drive)
		{
			if (!drive.HasPasswordOrAppPassword)
				return Strings.Get("ProofLabel_Key", drive.RecoveryKeyID);
			return drive.HasRecoveryKey ? Strings.Get("ProofLabel_PasswordOrKey", drive.RecoveryKeyID) : Strings.Get("ProofLabel_Password");
		}

		public SecureString Password => textNew.SecurePassword;

		internal NewPassword Entered => new NewPassword { Password = textNew.SecurePassword, Proof = _needsProof ? textProof.SecurePassword : null };

		/// <summary>Brings back what was entered before, so one mistake doesn't mean typing it all again.</summary>
		internal void ShowError(NewPassword entered, string error)
		{
			textProof.SetPassword(entered.Proof);
			textNew.SetPassword(entered.Password);
			textAgain.SetPassword(entered.Password);
			textError.Text = error;
		}

		private void Window_Loaded(object sender, RoutedEventArgs e)
		{
			(_needsProof ? textProof : textNew).FocusInput();
		}

		private void ButtonSet_Click(object sender, RoutedEventArgs e)
		{
			// A recovery key entered as the new password is its own proof.
			if (_needsProof && textProof.SecurePassword.Length == 0 && !BitLocker.Lib.Bitlocker.IsRecoveryKey(textNew.Password))
			{
				textError.Text = Strings.Get(_hasPassword ? "EnterPasswordOrKey" : "EnterKey");
				textProof.FocusInput();
			}
			else if (textNew.SecurePassword.Length < _minimumLength)
			{
				textError.Text = Strings.Get("UseAtLeast", _minimumLength);
				textNew.FocusInput();
			}
			else if (textNew.Password != textAgain.Password)
			{
				textError.Text = Strings.Get("PasswordsDontMatch");
				textAgain.SelectAll();
				textAgain.FocusInput();
			}
			else
			{
				DialogResult = true;
			}
		}
	}
}
