using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.Win32;

namespace BitLocker.Lib
{
	/// <summary>
	/// The language the user reads the app in. Dates and numbers follow it too.
	/// </summary>
	public static class UserLanguage
	{
		public const string English = "en";

		private const string ValueName = "Language";

		// Replaced in tests.
		internal static string SettingsKey = @"Software\BitLocker Manager";

		// What Windows uses, from before this class changes anything.
		private static readonly CultureInfo WindowsLanguage = CultureInfo.CurrentUICulture;
		private static readonly CultureInfo WindowsFormats = CultureInfo.CurrentCulture;

		/// <summary>
		/// The languages there are translations for, with each one's own name for itself. Each has a file in the Languages folder.
		/// </summary>
		public static readonly IReadOnlyDictionary<string, string> Names = new Dictionary<string, string>
		{
			["de"] = "Deutsch",
			[English] = "English",
			["es"] = "Espa\u00F1ol",
			["fr"] = "Fran\u00E7ais",
			["it"] = "Italiano",
			["pt-BR"] = "Portugu\u00EAs (Brasil)",
			["ja"] = "\u65E5\u672C\u8A9E",
			["zh-Hans"] = "\u7B80\u4F53\u4E2D\u6587",
		};

		// .NET's own setting, CurrentUICulture, isn't enough: a change made in an async method is undone when the method ends.
		private static Choice _program = new Choice(Find(WindowsLanguage), WindowsFormats);

		[ThreadStatic]
		private static Choice _thread;

		/// <summary>The language in use. It always has a translation.</summary>
		public static string Current => (_thread ?? _program).Code;

		/// <summary>How to write dates and numbers. Use this instead of CurrentCulture for anything the user sees.</summary>
		public static CultureInfo Formats => (_thread ?? _program).Formats;

		/// <summary>The language the app uses if the user hasn't chosen one.</summary>
		public static string Default => Find(WindowsLanguage);

		/// <summary>The user's choice, or null to use the same language as Windows.</summary>
		public static string Saved
		{
			get
			{
				using (RegistryKey key = Registry.CurrentUser.OpenSubKey(SettingsKey))
					return key?.GetValue(ValueName) is string code && Names.ContainsKey(code) ? code : null;
			}
			set
			{
				try
				{
					using (RegistryKey key = Registry.CurrentUser.CreateSubKey(SettingsKey))
					{
						if (value == null)
							key.DeleteValue(ValueName, throwOnMissingValue: false);
						else
							key.SetValue(ValueName, value);
					}
				}
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException)
				{
					throw new BitlockerException(Strings.Get("LanguageNotSaved", ex.Message.Trim()), ex);
				}
			}
		}

		internal static void RemoveForAllUsers()
		{
			foreach (string user in Registry.Users.GetSubKeyNames())
			{
				try
				{
					Registry.Users.DeleteSubKeyTree($@"{user}\{SettingsKey}", throwOnMissingSubKey: false);
				}
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException)
				{
					// Another user's, when not run by the installer.
				}
			}
		}

		/// <summary>Switches the whole program to a language, or to the same one as Windows if this is null.</summary>
		public static void Use(string code) => Use(code, WindowsFormats);

		internal static void Use(string code, CultureInfo region) => _program = new Choice(code ?? Default, region);

		/// <summary>
		/// Switches this thread to a caller's language until the result is disposed. For the service, which answers several
		/// users and so has no language of its own.
		/// </summary>
		/// <param name="formats">The name of the caller's culture for dates and numbers.</param>
		internal static IDisposable UseHere(string code, string formats)
		{
			var previous = new Restore(_thread);
			// Both come from another program, so don't trust them to be right.
			_thread = new Choice(code != null && Names.ContainsKey(code) ? code : English, FindCulture(formats));
			return previous;
		}

		internal static string Find(CultureInfo culture)
		{
			for (CultureInfo c = culture; c.Name != ""; c = c.Parent)
			{
				if (Names.ContainsKey(c.Name))
					return c.Name;
			}
			// Better than English for someone who reads Portuguese from Portugal.
			return culture.TwoLetterISOLanguageName == "pt" ? "pt-BR" : English;
		}

		/// <summary>
		/// Keeps the user's own region if it has the same language, such as Australia for English. Otherwise a sentence
		/// could have a date in another language in the middle of it.
		/// </summary>
		internal static CultureInfo GetFormats(string code, CultureInfo region)
		{
			CultureInfo language = CultureInfo.GetCultureInfo(code);
			return region != null && !region.IsNeutralCulture && region.TwoLetterISOLanguageName == language.TwoLetterISOLanguageName
				? region : CultureInfo.CreateSpecificCulture(code);
		}

		private static CultureInfo FindCulture(string name)
		{
			try
			{
				return string.IsNullOrEmpty(name) ? null : CultureInfo.GetCultureInfo(name);
			}
			catch (CultureNotFoundException)
			{
				return null;
			}
		}

		private sealed class Choice
		{
			public readonly string Code;
			public readonly CultureInfo Formats;

			public Choice(string code, CultureInfo region)
			{
				Code = code;
				Formats = GetFormats(code, region);
			}
		}

		private sealed class Restore : IDisposable
		{
			private readonly Choice _previous;

			public Restore(Choice previous)
			{
				_previous = previous;
			}

			public void Dispose() => _thread = _previous;
		}
	}
}
