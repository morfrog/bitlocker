using System.Security;
using System.Windows;
using Drive = BitLocker.Lib.DriveDetails;

namespace Bitlocker
{
	/// <summary>
	/// Asks for a new drive password, typed twice.
	/// </summary>
	public partial class SetPasswordWindow : Window
	{
		private readonly int _minimumLength;

		private readonly bool _needsProof;

		/// <param name="needsProof">Whether to ask for the current password or recovery key as well.</param>
		public SetPasswordWindow(Drive drive, bool needsProof = false)
		{
			InitializeComponent();
			_needsProof = needsProof;
			if (needsProof)
			{
				panelProof.Visibility = Visibility.Visible;
				labelProof.Content = ConfirmOwnerWindow.DescribeProof(drive);
			}
			_minimumLength = drive.MinimumPasswordLength;
			labelNew.Content = $"_New password (at least {_minimumLength} characters):";
			textIntro.Text = BitLocker.Lib.Bitlocker.EditionCanAddPasswords
				? $"This password will unlock {drive.Name} from now on. Any recovery key it has will still work."
				: $"This password will unlock {drive.Name} in this app, on this PC. File Explorer and other PCs will still ask for its recovery key." +
					$"\n\nMake sure you have the recovery key saved somewhere else (key ID {drive.RecoveryKeyID}). If you forget this password, it's the only way in.";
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
				textError.Text = "Enter the " + labelProof.Content.ToString().TrimStart('_').TrimEnd(':').ToLowerInvariant().Split('(')[0].Trim() + ".";
				textProof.FocusInput();
			}
			else if (textNew.SecurePassword.Length < _minimumLength)
			{
				textError.Text = $"Use at least {_minimumLength} characters.";
				textNew.FocusInput();
			}
			else if (textNew.Password != textAgain.Password)
			{
				textError.Text = "The passwords don't match.";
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
