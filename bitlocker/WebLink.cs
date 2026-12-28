using System;
using System.Diagnostics;
using System.IO;

namespace Bitlocker
{
	internal static class WebLink
	{
		/// <summary>
		/// Opens a web page. This app runs as administrator, so this goes through Explorer to open the browser as the
		/// normal user instead.
		/// </summary>
		public static void Open(Uri uri)
		{
			string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
			Process.Start(explorer, $"\"{uri.AbsoluteUri}\"");
		}
	}
}
