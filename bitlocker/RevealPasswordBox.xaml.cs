using System.Net;
using System.Security;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Bitlocker
{
	/// <summary>
	/// A password box with an eye button that shows what was typed.
	/// </summary>
	public partial class RevealPasswordBox : UserControl
	{
		public RevealPasswordBox()
		{
			InitializeComponent();
		}

		public string Password => textHidden.Password;

		public SecureString SecurePassword => textHidden.SecurePassword;

		public void SetPassword(SecureString password)
		{
			textHidden.Password = new NetworkCredential("", password).Password;
		}

		public void SelectAll()
		{
			textShown.SelectAll();
			textHidden.SelectAll();
		}

		public void FocusInput()
		{
			if (buttonReveal.IsChecked == true)
				textShown.Focus();
			else
				textHidden.Focus();
		}

		// Lets a label's shortcut key reach whichever box is showing.
		protected override void OnAccessKey(AccessKeyEventArgs e)
		{
			FocusInput();
		}

		private void ButtonReveal_Changed(object sender, RoutedEventArgs e)
		{
			// Only keep a readable copy while the password is being shown.
			bool reveal = buttonReveal.IsChecked == true;
			textShown.Text = reveal ? textHidden.Password : "";
			textShown.Visibility = reveal ? Visibility.Visible : Visibility.Collapsed;
			textHidden.Visibility = reveal ? Visibility.Collapsed : Visibility.Visible;
		}

		private void TextShown_TextChanged(object sender, TextChangedEventArgs e)
		{
			if (buttonReveal.IsChecked == true)
				textHidden.Password = textShown.Text;
		}
	}
}
