using System.Windows;

namespace Bitlocker
{
	/// <summary>
	/// The app's settings. The caller applies them if the dialog is accepted.
	/// </summary>
	public partial class SettingsWindow : Window
	{
		public SettingsWindow(bool runAtStartup, bool runMinimised)
		{
			InitializeComponent();
			checkStartup.IsChecked = runAtStartup;
			checkMinimised.IsChecked = runMinimised;
		}

		public bool RunAtStartup => checkStartup.IsChecked == true;

		public bool RunMinimised => RunAtStartup && checkMinimised.IsChecked == true;

		private void ButtonOK_Click(object sender, RoutedEventArgs e)
		{
			DialogResult = true;
		}
	}
}
