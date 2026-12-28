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
			UserLanguage.SettingsKey = $@"Software\BitLocker Manager tests {System.Diagnostics.Process.GetCurrentProcess().Id}";
			UserLanguage.Use(UserLanguage.English, CultureInfo.GetCultureInfo("en-US"));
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
			Assert.AreEqual("en-US", UserLanguage.Formats.Name);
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
		public void TheHelpIsTranslated() => WindowDriver.Run(() =>
		{
			UserLanguage.Use("en");
			string[] english = HelpWindow.ReadHelp().Split('\n');
			foreach (string code in UserLanguage.Names.Keys)
			{
				UserLanguage.Use(code);
				string help = HelpWindow.ReadHelp();
				string[] lines = help.Split('\n');
				Assert.AreEqual(english.Length, lines.Length, code + ": change every translation when the README changes");
				for (int i = 0; i < lines.Length; i++)
				{
					Assert.AreEqual(Regex.Match(english[i], @"^(#+ |- |> |\d\. |$)").Value, Regex.Match(lines[i], @"^(#+ |- |> |\d\. |$)").Value, $"{code} line {i + 1}");
					Assert.AreEqual(Regex.Matches(english[i], "`[^`]*`").Count, Regex.Matches(lines[i], "`[^`]*`").Count, $"{code} line {i + 1}");
				}
				// So that the help and the app call things the same.
				foreach (string key in new[] { "SetPasswordMenu", "TurnOffMenu", "StopLocking", "Refresh", "RunAtStartup", "RunMinimised", "LocksAtStartup" })
				{
					string name = Regex.Replace(Strings.Get(key), @"\(_.\)|_|\.\.\.", "");
					Assert.IsTrue(help.Contains($"**{name}**"), $"{code}: {name}");
				}
				var window = new HelpWindow();
				foreach (Match link in Regex.Matches(help, @"\]\((#[^)]*)\)"))
					Assert.IsNotNull(window.Contents.FindHeading(link.Groups[1].Value), $"{code}: {link.Value}");
				window.Close();
			}
		});

		[TestMethod]
		public void ANewLanguageStays() => WindowDriver.Run(() =>
		{
			Lib.EditionCanAddPasswords = false;
			StartupLocks[Q.DeviceID] = StartupLockState.On;
			MainWindow window = new WindowDriver().Window;
			Launcher.Watch(window, SingleInstance.Claim(SingleInstance.GetName("test " + Guid.NewGuid())));
			// One change after another, each starting from a click on Settings as it does in the app.
			foreach (string code in new[] { "de", "zh-Hans", "fr", "en" })
			{
				window = ChangeLanguage(window, code);
				CheckText(window, code);
				window.buttonRefresh.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
				WindowDriver.WaitUntil(() => window.buttonRefresh.IsEnabled);
				CheckText(window, code);
			}
			window.Close();
		});

		/// <summary>Chooses a language in Settings, and returns the window that replaces this one.</summary>
		private static MainWindow ChangeLanguage(MainWindow window, string code)
		{
			window._showSettings = s =>
			{
				s.listLanguages.SelectedValue = code;
				s.Close();
				return true;
			};
			MainWindow next = null;
			Action reopen = window._languageChanged;
			window._languageChanged = () =>
			{
				reopen();
				next = PresentationSource.CurrentSources.Cast<PresentationSource>().Select(s => s.RootVisual).OfType<MainWindow>()
					.Single(m => m != window && m.IsVisible);
			};
			window.buttonSettings.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
			WindowDriver.WaitUntil(() => next?.buttonRefresh.IsEnabled == true);
			return next;
		}

		/// <summary>Checks text that is made after the window opens, as well as text that is there from the start.</summary>
		private void CheckText(MainWindow window, string code)
		{
			string Expected(string key) => Strings.Find(code, key);

			DriveDetails q = window.listDrives.Items.Cast<DriveDetails>().Single(d => d.DeviceID == Q.DeviceID);
			Assert.AreEqual(Expected("LocksAtStartup"), q.AutoUnlockText);
			Assert.AreEqual(Expected("On"), window.listDrives.Items.Cast<DriveDetails>().Single(d => d.DeviceID == R.DeviceID).AutoUnlockText);
			Assert.AreEqual(Expected("UnlockedStatus"), q.Status);
			Assert.AreEqual(Expected("Yes"), q.HasPasswordText);
			Assert.AreEqual(code == "fr" ? "1,0 To" : code == "de" ? "1,0 TB" : "1.0 TB", q.SizeText.Replace('\u00A0', ' '));
			CollectionAssert.AreEqual(new[] { "ColumnDrive", "ColumnSize", "ColumnStatus", "ColumnAutoUnlock", "ColumnHasPassword" }.Select(Expected).ToList(),
				window.Columns.Select(c => c.Title).ToList());

			window.listDrives.SelectedItem = q;
			WindowDriver.Pump();
			Assert.AreEqual(Expected("SetPasswordMenu"), window.menuSetPassword.Header);
			Assert.AreEqual(Expected("HasWindowsPassword"), window.menuSetPassword.ToolTip);
			Assert.AreEqual(Expected("StopLocking"), window.menuDisableAutoUnlock.Header);
			window.listDrives.SelectedItem = window.listDrives.Items.Cast<DriveDetails>().Single(d => d.DeviceID == R.DeviceID);
			WindowDriver.Pump();
			Assert.AreEqual(Expected("TurnOffMenu"), window.menuDisableAutoUnlock.Header);

			string about = null;
			window._showAbout = a => about = a.Title;
			window.menuAbout.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
			Assert.AreEqual(Expected("AboutTitle"), about);

			void CheckTitle(Window dialog, string key)
			{
				Assert.AreEqual(Expected(key), dialog.Title);
				dialog.Close();
			}
			CheckTitle(new SetPasswordWindow(Read(R), true), "SetPasswordTitle");
			CheckTitle(new ConfirmOwnerWindow(Read(R)), "OwnerTitle");
			CheckTitle(new DisableAutoUnlockWindow(new List<DriveDetails> { Read(R) }, null), "TurnOffTitle");
			CheckTitle(new SettingsWindow(false, false), "SettingsTitle");
			CheckTitle(new HelpWindow(), "HelpTitle");
		}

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
