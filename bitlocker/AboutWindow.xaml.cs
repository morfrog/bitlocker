using System;
using System.Reflection;
using System.Windows;
using System.Windows.Navigation;
using BitLocker.Lib;

namespace Bitlocker
{
	/// <summary>
	/// Shows the app's version, licence and home page.
	/// </summary>
	public partial class AboutWindow : Window
	{
		// Replaced in tests, so they don't open a browser.
		internal Action<Uri> _openLink = WebLink.Open;

		public AboutWindow()
		{
			InitializeComponent();
			Assembly app = typeof(AboutWindow).Assembly;
			textVersion.Text = Strings.Get("Version", app.GetName().Version.ToString(3));
			textCopyright.Text = app.GetCustomAttribute<AssemblyCopyrightAttribute>().Copyright;
		}

		private void LinkProject_RequestNavigate(object sender, RequestNavigateEventArgs e)
		{
			_openLink(e.Uri);
			e.Handled = true;
		}
	}
}
