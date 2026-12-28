using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Resources;

namespace BitLocker.Lib
{
	/// <summary>
	/// The text the user sees, in the current language. It comes from the files in the Languages folder.
	/// </summary>
	/// <remarks>
	/// The translations are inside this library. The usual separate library for each language would be more files to sign and
	/// check, and Windows would look for them wherever the program runs.
	/// </remarks>
	public static class Strings
	{
		private static readonly Dictionary<string, ResourceManager> Files = UserLanguage.Names.Keys.ToDictionary(c => c,
			c => new ResourceManager("BitLocker.Lib.Languages." + c, typeof(Strings).Assembly));

		public static string Get(string key, params object[] values)
		{
			string text = Find(UserLanguage.Current, key) ?? Find(UserLanguage.English, key) ?? key;
			return values.Length == 0 ? text : string.Format(CultureInfo.CurrentCulture, text, values);
		}

		/// <summary>Gets a message about one or more drives. The key has one version for each, ending in _One and _Many.</summary>
		public static string ForDrives(string key, ICollection<string> names) => Get(key + (names.Count == 1 ? "_One" : "_Many"), List(names));

		public static string List(IEnumerable<string> names) => string.Join(Get("ListSeparator"), names);

		/// <summary>Puts sentences together, leaving out any that are empty.</summary>
		public static string Join(params string[] sentences)
		{
			string language = UserLanguage.Current;
			return string.Join(language == "ja" || language == "zh-Hans" ? "" : " ", sentences.Where(s => !string.IsNullOrEmpty(s)));
		}

		public static string FormatDate(DateTime date) => date.ToString(Get("DateFormat"), CultureInfo.CurrentCulture);

		// Naming the neutral culture stops this from looking for a separate library.
		internal static string Find(string language, string key) => Files[language].GetString(key, CultureInfo.InvariantCulture);
	}
}
