using System.Collections.Generic;
using System.Linq;
using System.Windows;
using BitLocker.Lib;

namespace Bitlocker
{
	/// <summary>
	/// The app's settings. The caller applies them if the dialog is accepted.
	/// </summary>
	public partial class SettingsWindow : Window
	{
		public SettingsWindow(bool runAtStartup, bool runMinimised, string language = null)
		{
			InitializeComponent();
			checkStartup.IsChecked = runAtStartup;
			checkMinimised.IsChecked = runMinimised;
			// A list can't have null as a key, so an empty one means the same as Windows.
			listLanguages.ItemsSource = new[] { new KeyValuePair<string, string>("", Strings.Get("WindowsLanguage", UserLanguage.Names[UserLanguage.Default])) }.Concat(UserLanguage.Names);
			listLanguages.SelectedValue = language ?? "";
		}

		public bool RunAtStartup => checkStartup.IsChecked == true;

		public bool RunMinimised => RunAtStartup && checkMinimised.IsChecked == true;

		/// <summary>The chosen language, or null to use the same one as Windows.</summary>
		public string ChosenLanguage => (string)listLanguages.SelectedValue == "" ? null : (string)listLanguages.SelectedValue;

		private void ButtonOK_Click(object sender, RoutedEventArgs e)
		{
			DialogResult = true;
		}
	}
}
