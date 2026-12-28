using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Documents;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bitlocker.Tests
{
	[TestClass]
	public class HelpTests : TestDrives
	{
		private static string TextOf(FlowDocument document) => new TextRange(document.ContentStart, document.ContentEnd).Text;

		private static List<Hyperlink> LinksIn(DependencyObject parent) => LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>()
			.SelectMany(c => LinksIn(c).Concat(c is Hyperlink link ? new[] { link } : new Hyperlink[0])).ToList();

		[TestMethod]
		public void TheReadmeIsShownWithoutTheDeveloperSections() => WindowDriver.Run(() =>
		{
			var opened = new List<string>();
			var window = new HelpWindow { _openLink = u => opened.Add(u.AbsoluteUri) };
			string text = TextOf(window.Contents.Document);
			StringAssert.Contains(text, "Making a password-protected drive on Windows Home");
			StringAssert.Contains(text, "How this works on Windows Home");
			foreach (string unwanted in new[] { "Test Explorer", "Bitlocker.sln", "**", "](", "`", "##" })
				Assert.IsFalse(text.Contains(unwanted), unwanted);

			foreach (Hyperlink link in LinksIn(window.Contents.Document))
				link.DoClick();
			CollectionAssert.AreEquivalent(new[] { "https://account.microsoft.com/devices/recoverykey", "https://github.com/morfrog/bitlocker/releases/latest" }, opened.Distinct().ToList());
			foreach (string target in new[] { "#making-a-password-protected-drive-on-windows-home", "#passwords-on-windows-home" })
				Assert.IsNotNull(window.Contents.FindHeading(target), target);
			window.Close();
		});

		[TestMethod]
		public void MarkdownIsFormatted() => WindowDriver.Run(() =>
		{
			var opened = new List<Uri>();
			var markdown = new MarkdownDocument("# Title: one\n\nSome **bold `code`** text\n\n- a\n- b\n\n1. c\n\n> quote\n[web](https://example.com/) [file](x.txt) [bad](file:///c:/x)",
				opened.Add);
			List<Block> blocks = markdown.Document.Blocks.ToList();
			Assert.AreEqual(6, blocks.Count);
			Assert.AreSame(blocks[0], markdown.FindHeading("#title-one"));
			Assert.IsTrue(((Paragraph)blocks[1]).Inlines.OfType<Bold>().Single().Inlines.OfType<Run>().Any(r => r.Text == "code"));
			Assert.AreEqual(2, ((List)blocks[2]).ListItems.Count);
			Assert.AreEqual(TextMarkerStyle.Decimal, ((List)blocks[3]).MarkerStyle);
			LinksIn(blocks[5]).Single().DoClick();
			Assert.AreEqual("https://example.com/", opened.Single().AbsoluteUri, "only web pages should open");
		});

		[TestMethod]
		public void TheButtonOpensOneWindow() => WindowDriver.Run(w =>
		{
			w.Click(w.Window.buttonHelp);
			w.Click(w.Window.buttonHelp);
			HelpWindow help = w.Window.OwnedWindows.OfType<HelpWindow>().Single();
			Assert.IsTrue(w.Window.IsEnabled && w.Window.buttonRefresh.IsEnabled, "the app should stay usable");
			help.Close();
			w.Click(w.Window.buttonHelp);
			Assert.AreEqual(1, w.Window.OwnedWindows.OfType<HelpWindow>().Count(h => h.IsVisible));
		});
	}
}
