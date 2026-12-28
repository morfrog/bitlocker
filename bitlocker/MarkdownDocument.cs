using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace Bitlocker
{
	/// <summary>
	/// Turns the simple Markdown used in this project's README into a document. It handles headings, paragraphs, quotes,
	/// one level of lists, bold, code and links, and shows anything else as plain text.
	/// </summary>
	internal class MarkdownDocument
	{
		private static readonly Regex Heading = new Regex(@"^(#{1,6}) (.+)$");
		private static readonly Regex Bullet = new Regex(@"^- (.+)$");
		private static readonly Regex Number = new Regex(@"^[0-9]+\. (.+)$");
		private static readonly Regex Quote = new Regex(@"^> (.+)$");
		private static readonly Regex Formatting = new Regex(@"\*\*(?<bold>.+?)\*\*|`(?<code>.+?)`|\[(?<link>.+?)\]\((?<target>.+?)\)");

		// Headings by the name that links to them use, which is the same as on GitHub.
		private readonly Dictionary<string, Block> _headings = new Dictionary<string, Block>();
		private readonly Action<Uri> _openLink;

		/// <param name="openLink">Opens a link to a web page.</param>
		public MarkdownDocument(string markdown, Action<Uri> openLink)
		{
			_openLink = openLink;
			List list = null;
			foreach (string line in markdown.Split('\n').Select(l => l.TrimEnd()))
			{
				Match match;
				if (line == "")
				{
					list = null;
				}
				else if ((match = Heading.Match(line)).Success)
				{
					int level = match.Groups[1].Length;
					string title = match.Groups[2].Value;
					Paragraph heading = CreateParagraph(title);
					heading.FontSize = level == 1 ? 22 : level == 2 ? 17 : 14;
					heading.FontWeight = FontWeights.SemiBold;
					heading.Margin = new Thickness(0, level == 1 ? 0 : 16, 0, 6);
					heading.KeepWithNext = true;
					_headings[GetLinkName(title)] = heading;
					Document.Blocks.Add(heading);
				}
				else if ((match = Bullet.Match(line)).Success)
				{
					AddListItem(ref list, TextMarkerStyle.Disc, match.Groups[1].Value);
				}
				else if ((match = Number.Match(line)).Success)
				{
					AddListItem(ref list, TextMarkerStyle.Decimal, match.Groups[1].Value);
				}
				else if ((match = Quote.Match(line)).Success)
				{
					Paragraph quote = CreateParagraph(match.Groups[1].Value);
					quote.BorderBrush = Brushes.Goldenrod;
					quote.BorderThickness = new Thickness(3, 0, 0, 0);
					quote.Padding = new Thickness(10, 2, 0, 2);
					Document.Blocks.Add(quote);
				}
				else
				{
					Document.Blocks.Add(CreateParagraph(line));
				}
			}
		}

		public FlowDocument Document { get; } = new FlowDocument
		{
			FontFamily = SystemFonts.MessageFontFamily,
			FontSize = 13,
			PagePadding = new Thickness(16),
			TextAlignment = TextAlignment.Left,
		};

		private void AddListItem(ref List list, TextMarkerStyle marker, string text)
		{
			if (list == null || list.MarkerStyle != marker)
			{
				list = new List { MarkerStyle = marker, Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(24, 0, 0, 0) };
				Document.Blocks.Add(list);
			}
			Paragraph item = CreateParagraph(text);
			item.Margin = new Thickness(0, 0, 0, 4);
			list.ListItems.Add(new ListItem(item));
		}

		private Paragraph CreateParagraph(string text)
		{
			var paragraph = new Paragraph { Margin = new Thickness(0, 0, 0, 8) };
			AddText(paragraph.Inlines, text);
			return paragraph;
		}

		private void AddText(InlineCollection inlines, string text)
		{
			int position = 0;
			foreach (Match match in Formatting.Matches(text))
			{
				inlines.Add(new Run(text.Substring(position, match.Index - position)));
				position = match.Index + match.Length;

				if (match.Groups["bold"].Success)
				{
					var bold = new Bold();
					AddText(bold.Inlines, match.Groups["bold"].Value);
					inlines.Add(bold);
				}
				else if (match.Groups["code"].Success)
				{
					inlines.Add(new Run(match.Groups["code"].Value) { FontFamily = new FontFamily("Consolas") });
				}
				else
				{
					inlines.Add(CreateLink(match.Groups["link"].Value, match.Groups["target"].Value));
				}
			}
			inlines.Add(new Run(text.Substring(position)));
		}

		private Inline CreateLink(string text, string target)
		{
			var link = new Hyperlink { ToolTip = target };
			AddText(link.Inlines, text);
			if (target.StartsWith("#"))
			{
				link.ToolTip = null;
				link.Click += (sender, e) => FindHeading(target)?.BringIntoView();
			}
			else if (Uri.TryCreate(target, UriKind.Absolute, out Uri uri) && uri.Scheme == Uri.UriSchemeHttps)
			{
				link.Click += (sender, e) => _openLink(uri);
			}
			else
			{
				return new Run(text); // It points to a file, which only works when reading the README itself.
			}
			return link;
		}

		/// <summary>Finds the heading that a link such as #building points to, or returns null.</summary>
		internal Block FindHeading(string target) => _headings.TryGetValue(target.TrimStart('#'), out Block heading) ? heading : null;

		private static string GetLinkName(string title)
		{
			return Regex.Replace(title.ToLowerInvariant(), @"[^\w\- ]", "").Replace(' ', '-');
		}
	}
}
