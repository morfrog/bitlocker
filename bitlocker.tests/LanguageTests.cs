using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Resources;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using BitLocker.Lib;
using BitlockerService;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Win32;
using Lib = BitLocker.Lib.Bitlocker;

namespace Bitlocker.Tests
{
	[TestClass]
	public class LanguageTests : TestDrives
	{
		/// <summary>The other tests expect English, whatever this PC uses, and mustn't change the user's own choice.</summary>
		[AssemblyInitialize]
		public static void UseEnglish(TestContext context)
		{
			UserLanguage.SettingsKey = @"Software\BitLocker Manager tests";
			UserLanguage.Use(UserLanguage.English);
			CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
		}

		[TestCleanup]
		public void ForgetLanguage()
		{
			UseEnglish(null);
			Registry.CurrentUser.DeleteSubKeyTree(UserLanguage.SettingsKey, throwOnMissingSubKey: false);
		}

		private static Dictionary<string, string> ReadFile(string code)
		{
			using (var reader = new ResourceReader(typeof(Strings).Assembly.GetManifestResourceStream($"BitLocker.Lib.Languages.{code}.resources")))
				return reader.Cast<System.Collections.DictionaryEntry>().ToDictionary(e => (string)e.Key, e => (string)e.Value);
		}

		private static string Placeholders(string text) => string.Join(" ", Regex.Matches(text, @"\{\d\}").Cast<Match>().Select(m => m.Value).OrderBy(p => p));

		[TestMethod]
		public void EveryLanguageHasAllTheText()
		{
			Dictionary<string, string> english = ReadFile("en");
			Assert.IsTrue(english.Count > 150);
			var problems = new List<string>();
			foreach (string code in UserLanguage.Names.Keys)
			{
				Dictionary<string, string> texts = ReadFile(code);
				problems.AddRange(english.Keys.Except(texts.Keys).Select(k => $"{code} {k}: missing"));
				problems.AddRange(texts.Keys.Except(english.Keys).Select(k => $"{code} {k}: not in English"));
				foreach (string key in english.Keys.Intersect(texts.Keys))
				{
					if (texts[key].Trim() == "")
						problems.Add($"{code} {key}: empty");
					if (Placeholders(texts[key]) != Placeholders(english[key]))
						problems.Add($"{code} {key}: different placeholders");
					if (texts[key].Count(c => c == '_') != english[key].Count(c => c == '_'))
						problems.Add($"{code} {key}: different Alt letters");
					string.Format(texts[key], 1, 2, 3, 4); // Throws if the braces are wrong.
				}
			}
			Assert.AreEqual("", string.Join("\n", problems));
		}

		[TestMethod]
		public void AltLettersDontClash()
		{
			string[][] together =
			{
				new[] { "Unlock", "PasswordLabel", "Help", "Settings", "Lock", "Refresh" },
				new[] { "SetPasswordMenu", "TurnOffMenu" }, new[] { "SetPasswordMenu", "StopLocking" },
				new[] { "RunAtStartup", "RunMinimised", "LanguageLabel" },
				new[] { "ProofLabel_PasswordOrKey", "NewPasswordLabel", "AgainLabel", "SetPasswordButton" },
				new[] { "ProofLabel_Password", "NewPasswordLabel", "AgainLabel", "SetPasswordButton" },
				new[] { "ProofLabel_Key", "NewPasswordLabel", "AgainLabel", "SetPasswordButton" },
			};
			foreach (string code in UserLanguage.Names.Keys)
			{
				foreach (string[] keys in together)
				{
					List<char> letters = keys.Select(k => char.ToUpperInvariant(Regex.Match(Strings.Find(code, k), "_(.)").Groups[1].Value[0])).ToList();
					Assert.IsTrue(letters.All(l => l >= 'A' && l <= 'Z'), $"{code} {keys[0]}: {string.Concat(letters)}");
					Assert.AreEqual(letters.Count, letters.Distinct().Count(), $"{code} {keys[0]}: {string.Concat(letters)}");
				}
			}
		}

		[TestMethod]
		public void OtherLanguagesUseTheNearestOne()
		{
			foreach (string[] pair in new[] { new[] { "en-AU", "en" }, new[] { "de-AT", "de" }, new[] { "pt-BR", "pt-BR" }, new[] { "pt-PT", "pt-BR" },
				new[] { "zh-CN", "zh-Hans" }, new[] { "zh-SG", "zh-Hans" }, new[] { "zh-TW", "en" }, new[] { "ja-JP", "ja" }, new[] { "nl-NL", "en" }, new[] { "", "en" } })
				Assert.AreEqual(pair[1], UserLanguage.Find(CultureInfo.GetCultureInfo(pair[0])), pair[0]);
		}

		[TestMethod]
		public void SizesAndDatesFollowTheLanguage()
		{
			var date = new DateTime(2026, 3, 8);
			void Check(string code, string region, string size, string expectedDate)
			{
				using (UserLanguage.UseHere(code, region))
				{
					Assert.AreEqual(size, Lib.FormatSize(1610612736).Replace('\u00A0', ' '));
					Assert.AreEqual(expectedDate, Strings.FormatDate(date));
				}
			}
			Check("en", "en-AU", "1.5 GB", "8 March 2026");
			Check("de", "en-AU", "1,5 GB", "8. M\u00E4rz 2026");
			Check("de", "de-CH", "1.5 GB", "8. M\u00E4rz 2026"); // The Swiss write decimals differently.
			Check("fr", "fr-FR", "1,5 Go", "8 mars 2026");
			Check("pt-BR", null, "1,5 GB", "8 de mar\u00E7o de 2026");
			Check("ja", "ja-JP", "1.5 GB", "2026\u5E743\u67088\u65E5");
			Assert.AreEqual("en", UserLanguage.Current, "the language should go back afterwards");
			Assert.AreEqual("en-US", CultureInfo.CurrentCulture.Name);
		}

		[TestMethod]
		public void BadLanguagesFromACallerAreIgnored()
		{
			foreach (string bad in new[] { null, "", "xx", "..\\en", new string('a', 500) })
			{
				using (UserLanguage.UseHere(bad, bad))
					Assert.AreEqual("That password is incorrect.", Strings.Get("WrongPassword"));
			}
		}

		[TestMethod]
		public void TheServiceAnswersInTheCallersLanguage()
		{
			var secret = Handshake.CreateChallenge();
			string name = "bitlocker.tests " + Guid.NewGuid();
			PipeServer.FailedUnlockDelay = TimeSpan.Zero;
			using (var server = new PipeServer(name, new DriveService(needsProof: true), id => true, secret))
			{
				server.Start();
				var client = new ServiceClient(name, () => System.Diagnostics.Process.GetCurrentProcess().Id, () => secret);
				foreach (string code in new[] { "de", "ja", "en" })
				{
					using (UserLanguage.UseHere(code, null))
					{
						Assert.AreEqual(Strings.Find(code, "WrongPassword"),
							Assert.ThrowsException<BitlockerException>(() => client.Unlock(E.DeviceID, "wrong")).Message);
						Assert.AreEqual(Strings.Find(code, "Locked"), client.GetDrives().Single(d => d.DeviceID == E.DeviceID).Status);
					}
				}
			}
		}

		[TestMethod]
		public void TheChoiceIsRemembered() => WindowDriver.Run(w =>
		{
			Assert.IsNull(UserLanguage.Saved);
			void Choose(string code)
			{
				w.Settings = s =>
				{
					Assert.AreEqual(1 + UserLanguage.Names.Count, s.listLanguages.Items.Count);
					Assert.AreEqual(UserLanguage.Saved ?? "", s.listLanguages.SelectedValue);
					s.listLanguages.SelectedValue = code;
					return true;
				};
				w.Click(w.Window.buttonSettings);
			}

			Choose("");
			Assert.AreEqual(0, w.LanguageChanges, "nothing changed");
			Choose("fr");
			Assert.AreEqual("fr", UserLanguage.Saved);
			Assert.AreEqual(1, w.LanguageChanges);
			Choose("");
			Assert.IsNull(UserLanguage.Saved);
			Assert.AreEqual(2, w.LanguageChanges);

			using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UserLanguage.SettingsKey))
				key.SetValue("Language", "xx");
			Assert.IsNull(UserLanguage.Saved, "a language there's no translation for");
		});

		[TestMethod]
		public void TheWindowOpensAgainInTheNewLanguage() => WindowDriver.Run(w =>
		{
			string name = SingleInstance.GetName("test " + Guid.NewGuid());
			SingleInstance instance = SingleInstance.Claim(name);
			instance.Watch(w.Window);
			w.Window.Width = 700;
			UserLanguage.Use("de");
			var next = new WindowDriver(w.Window.Reopen());
			instance.Watch(next.Window);
			w.Window.Close();
			Assert.IsTrue(SingleInstance.IsRunning(name, show: false), "closing the old window shouldn't let another copy start");
			Assert.AreEqual(Strings.Find("de", "Lock"), next.Window.buttonLock.Content);
			Assert.AreEqual(700, next.Window.Width);
			Assert.IsTrue(next.Window.listDrives.Items.Cast<DriveDetails>().Any(d => d.Status == Strings.Find("de", "Locked")));
			next.Window.Close();
			Assert.IsFalse(SingleInstance.IsRunning(name, show: false));
		});

		[TestMethod]
		public void ThePhraseCanBeTypedWithoutAccents() => WindowDriver.Run(() =>
		{
			UserLanguage.Use("es");
			var window = new DisableAutoUnlockWindow(new List<DriveDetails> { Read(Q) }, null);
			string phrase = (string)typeof(DisableAutoUnlockWindow).GetField("_phrase", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(window);
			Assert.IsTrue(Strings.Find("es", "PhraseKey") == phrase || Strings.Find("es", "PhrasePassword") == phrase);
			window.textConfirm.Text = phrase.ToUpperInvariant().Replace('\u00D1', 'N');
			Assert.IsTrue(window.buttonTurnOff.IsEnabled);
			window.textConfirm.Text = phrase.Substring(1);
			Assert.IsFalse(window.buttonTurnOff.IsEnabled);
			window.Close();
		});
	}
}
