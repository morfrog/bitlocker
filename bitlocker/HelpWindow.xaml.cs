using System;
using System.IO;
using System.Windows;
using BitLocker.Lib;

namespace Bitlocker
{
	/// <summary>
	/// Shows the parts of the README that are about using the app.
	/// </summary>
	public partial class HelpWindow : Window
	{
		// The first section that is only for developers. Nothing from here on is shown.
		private const string FirstDeveloperSection = "\n## Building";

		// Replaced in tests, so they don't open a browser.
		internal Action<Uri> _openLink = WebLink.Open;

		public HelpWindow()
		{
			InitializeComponent();
			Contents = new MarkdownDocument(ReadHelp(), uri => _openLink(uri));
			viewer.Document = Contents.Document;
			if (UserLanguage.Current == UserLanguage.English)
				textEnglish.Visibility = Visibility.Collapsed;
		}

		internal MarkdownDocument Contents { get; }

		private static string ReadHelp()
		{
			using (Stream stream = typeof(HelpWindow).Assembly.GetManifestResourceStream("Help.md"))
			using (var reader = new StreamReader(stream))
			{
				string readme = reader.ReadToEnd().Replace("\r\n", "\n");
				int end = readme.IndexOf(FirstDeveloperSection, StringComparison.Ordinal);
				return end < 0 ? readme : readme.Substring(0, end);
			}
		}

		private void ButtonClose_Click(object sender, RoutedEventArgs e)
		{
			Close();
		}
	}
}
