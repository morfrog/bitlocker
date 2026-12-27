using System.Security;
using System.Windows;

namespace Bitlocker
{
	/// <summary>
	/// Asks for a new drive password, typed twice.
	/// </summary>
	public partial class SetPasswordWindow : Window
	{
		// BitLocker's default minimum. Windows reports an error if group policy asks for more.
		private const int MinimumLength = 8;

		public SetPasswordWindow(string driveName)
		{
			InitializeComponent();
			textIntro.Text = $"This password will unlock {driveName} from now on. Any recovery key it has will still work.";
		}

		public SecureString Password => textNew.SecurePassword;

		private void Window_Loaded(object sender, RoutedEventArgs e)
		{
			textNew.FocusInput();
		}

		private void ButtonSet_Click(object sender, RoutedEventArgs e)
		{
			if (textNew.SecurePassword.Length < MinimumLength)
			{
				textError.Text = $"Use at least {MinimumLength} characters.";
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
