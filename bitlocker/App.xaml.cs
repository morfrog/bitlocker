using System;
using System.Security;
using System.Windows;
using BitLocker.Lib;

namespace Bitlocker
{
	/// <summary>
	/// Interaction logic for App.xaml
	/// </summary>
	public partial class App : Application
	{
		// Text in the user's language comes from a library, so it can't be used until the libraries are checked.
		private bool _trusted;

		protected override void OnStartup(StartupEventArgs e)
		{
			base.OnStartup(e);
			// Afterwards the app closes as usual, and Windows records the full details in its event log.
			AppDomain.CurrentDomain.UnhandledException += (s, args) =>
				MessageBox.Show(_trusted ? DescribeCrash(args.ExceptionObject) : args.ExceptionObject.ToString(), "BitLocker Manager", MessageBoxButton.OK, MessageBoxImage.Error);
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
			_trusted = true;
			Launcher.Start(this, e.Args);
		}

		internal static string DescribeCrash(object error)
		{
			var ex = error as Exception;
			return Strings.Get("Crash", $"{ex?.GetType().Name}: {ex?.Message}");
		}
	}
}
