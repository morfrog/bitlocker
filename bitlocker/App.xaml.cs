using System.Security;
using System.Windows;

namespace Bitlocker
{
	/// <summary>
	/// Interaction logic for App.xaml
	/// </summary>
	public partial class App : Application
	{
		protected override void OnStartup(StartupEventArgs e)
		{
			base.OnStartup(e);
			try
			{
				// This has to come before anything that uses a library.
				TrustedFiles.Check();
			}
			catch (SecurityException ex)
			{
				MessageBox.Show(ex.Message, "BitLocker Manager", MessageBoxButton.OK, MessageBoxImage.Error);
				Shutdown(1);
				return;
			}
			Launcher.Start(this, e.Args);
		}
	}
}
