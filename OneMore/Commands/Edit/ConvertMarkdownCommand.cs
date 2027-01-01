//************************************************************************************************
// Copyright © 2024 Steven M Cohn. All rights reserved.
//************************************************************************************************

namespace River.OneMoreAddIn.Commands
{
	using River.OneMoreAddIn.Models;
	using River.OneMoreAddIn.Settings;
	using System;
	using System.IO;
	using System.Linq;
	using System.Text.RegularExpressions;
	using System.Threading.Tasks;
	using System.Xml.Linq;
	using Resx = Properties.Resources;


	/// <summary>
	/// Convert the selected markdown text to OneNote native content.
	/// </summary>
	internal class ConvertMarkdownCommand : Command
	{
		public ConvertMarkdownCommand()
		{
		}


		public override async Task Execute(params object[] args)
		{
			using var one = new OneNote(out var page, out var ns);
			if (page is null || !page.IsValid)
			{
				return;
			}

			var range = new SelectionRange(page);
			var selectedRuns = range.GetSelections(true);

			var allContent =
				range.Scope == SelectionScope.TextCursor ||
				range.Scope == SelectionScope.SpecialCursor;

			if (range.Scope == SelectionScope.TextCursor)
			{
				// a plain caret with no highlighted text splits its paragraph's text run
				// into two runs around an empty CDATA[] marking the cursor position; undo
				// that split so the paragraph isn't corrupted during extraction below
				range.Deselect();
			}

			var editor = new PageEditor(page) { AllContent = allContent };

			var markdownSettings = new SettingsProvider().GetCollection(nameof(MarkdownSheet));
			var gfmLineBreaks = markdownSettings.Get("gfmLineBreaks", false);
			var singleSpacing = markdownSettings.Get("singleSpacing", false);
			var blankBeforeHeadings = markdownSettings.Get("blankBeforeHeadings", false);

			var outlines = allContent
				? page.BodyOutlines
				: selectedRuns.Select(e => e.FirstAncestor(ns + "Outline")).Distinct();

			// cache all OE objectIDs, compare against later, to only space out new OEs
			var paragraphIDs = outlines.Descendants(ns + "OE")
				.Select(e => e.Attribute("objectID").Value).ToList();

			// process each outline in sequence. By scoping to an outline, PageReader/Editor
			// can maintain positional context and scope updates to the outline

			foreach (var outline in outlines.ToList())
			{
				var content = editor.ExtractSelectedContent(outline);

				if (editor.Anchor is null)
				{
					// outline has no OE content to anchor to (e.g. an empty outline/text
					// box on the page); nothing to convert or insert here
					logger.Debug("skipping outline with no anchor");
					continue;
				}

				logger.Debug("outline - - - - - - - - - - - - - - - - - - - - - -");
				logger.Debug(content);
				logger.Debug("/outline");

				var paragraphs = content.Elements(ns + "OE").ToList();

				var reader = new PageReader(page)
				{
					// configure to read for markdown
					IndentationPrefix = "\n",
					Indentation = ">",
					ColumnDivider = "|",
					ParagraphDivider = "<br>",
					TableSides = "|"
				};

				var filepath = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

				var text = reader.ReadTextFrom(paragraphs, allContent);
				text = Regex.Replace(text, @"<br>([\n\r]+|$)", "$1");

				string body;
				try
				{
					body = OneMoreDig.ConvertMarkdownToHtml(
						filepath, text, gfmLineBreaks, singleSpacing, blankBeforeHeadings);
				}
				catch (Exception exc) when (exc is FileNotFoundException or FileLoadException)
				{
					// a dependency such as Markdig.Signed.dll is missing or blocked
					logger.WriteLine("error loading markdown component", exc);
					ShowError(Resx.ConvertMarkdownCommand_missingComponent);
					return;
				}

				editor.InsertAtAnchor(new XElement(ns + "HTMLBlock",
					new XElement(ns + "Data",
						new XCData($"<html><body>{body}</body></html>")
						)
					));
			}

			// update will remove unmodified omHash outlines from the in-memory Page
			await one.Update(page);

			// Pass 2, cleanup...

			// find and convert headers based on styles
			page = await one.GetPage(page.PageId, OneNote.PageDetail.Basic);

			// re-reference paragraphs by ID from newly loaded Page instance
			var touched = page.Root.Descendants(ns + "OE")
				.Where(e => !paragraphIDs.Contains(e.Attribute("objectID").Value))
				.ToList();

			if (touched.Any())
			{
				var converter = new MarkdownConverter(page);

				converter
					.RewriteHeadings(touched, blankBeforeHeadings)
					.RewriteBlankLines(touched)
					.RewriteTodo(touched)
					.RewriteCode(touched)
					.RewriteInlineCode(touched)
					.RewriteListMarkers(touched)
					.RewriteMath(touched)
					.SpaceOutParagraphs(touched, singleSpacing ? 0f : 12f);

				// force a full update: OptimizeForSave's omHash-based "unchanged, skip
				// it" shortcut must not be allowed to discard these targeted edits
				await one.Update(page, force: true);
			}
		}
	}
}
