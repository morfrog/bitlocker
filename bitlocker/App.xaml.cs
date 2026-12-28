using System;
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
			// Afterwards the app closes as usual, and Windows records the full details in its event log.
			AppDomain.CurrentDomain.UnhandledException += (s, args) =>
				MessageBox.Show(DescribeCrash(args.ExceptionObject), "BitLocker Manager", MessageBoxButton.OK, MessageBoxImage.Error);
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

		internal static string DescribeCrash(object error)
		{
			var ex = error as Exception;
			return "BitLocker Manager has to close because of an unexpected error. Your drives stay as they are.\n\n" +
				$"{ex?.GetType().Name}: {ex?.Message}\n\n" +
				"Press Ctrl+C to copy this. For the full details, look in Event Viewer under Windows Logs > Application.";
		}
	}
}
