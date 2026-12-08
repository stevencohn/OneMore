//************************************************************************************************
// Copyright © 2026 Steven M Cohn. All rights reserved.
//************************************************************************************************

namespace River.OneMoreAddIn.Commands
{
	using River.OneMoreAddIn.Helpers.Extensions;
	using River.OneMoreAddIn.Models;
	using System.Diagnostics;
	using System.Drawing;
	using System.Linq;
	using System.Text;
	using System.Threading.Tasks;
	using System.Windows.Forms;
	using System.Xml.Linq;


	/// <summary>
	/// Shows a small popup, anchored near the current word, letting the user pick or type
	/// a hashtag to replace that word with. Bound to Alt+G and the Complete Hashtag ribbon
	/// button.
	/// </summary>
	internal class CompleteHashtagCommand : Command
	{
		private static CompleteHashtagDialog dialog;
		private static System.IDisposable pauseHandle;


		public CompleteHashtagCommand()
		{
			// prevent replay
			IsCancelled = true;
		}


		public override async Task Execute(params object[] args)
		{
			if (dialog != null)
			{
				// Single instance. This must be checked first, independent of the
				// re-entry guard below: RunModeless can block synchronously for the
				// dialog's ENTIRE lifetime (observed via logging - when
				// Application.MessageLoop is false at the point RunModeless is called,
				// it starts its own nested message loop and doesn't return until the
				// dialog closes). If the guard were still held at that point, every
				// repeated Alt+G pressed while the popup is open would bail out below
				// instead of ever reaching this elevate.
				logger.Debug("CompleteHashtagCommand.Execute: elevating existing dialog");
				dialog.Elevate();
				return;
			}

			using var guard = EnterOnce();
			if (guard is null)
			{
				// another invocation is concurrently in the brief setup below
				logger.Debug("CompleteHashtagCommand.Execute: already active, bailing out");
				return;
			}

			try
			{
				if (dialog != null)
				{
					// single instance
					dialog.Elevate();
					return;
				}

				string word;
				System.IntPtr windowHandle;

				await using (var one = new OneNote(out var page, out _))
				{
					// page is null when there is no current page, e.g. an empty section
					if (page is null)
					{
						logger.WriteLine("CompleteHashtagCommand.Execute: no current page");
						return;
					}

					var raw = new PageEditor(page) { WordChars = "-" }.GetSelectedText();
					word = raw.Trim().TrimStart('#');
					windowHandle = one.WindowHandle;
					logger.WriteLine($"CompleteHashtagCommand.Execute: raw='{raw}' word='{word}'");
					var sel = page.Root.Descendants(page.Namespace + "T")
						.FirstOrDefault(e => e.Attributes("selected").Any());
					logger.WriteLine("CompleteHashtagCommand.Execute: cursor OE = " +
						(sel?.Parent?.ToString(System.Xml.Linq.SaveOptions.DisableFormatting) ?? "none"));
				}

				// signal the background HashtagScanner to back off (longer inter-page
				// throttle) while we need uncontended SQLite access, same as HashtagCommand
				// does for HashtagDialog; the scanner writes to the same database these
				// reads hit, and can otherwise hold it busy long enough to be felt as a
				// multi-second hang here
				pauseHandle = HashtagServicePause.Hold();

				var watch = Stopwatch.StartNew();
				using var provider = new HashtagProvider();
				var names = provider.ReadTagNames().ToArray();
				var recent = provider.ReadLatestTagNames().ToArray();
				logger.Debug($"CompleteHashtagCommand.Execute: read {names.Length} tag names, " +
					$"{recent.Length} recent, in {watch.ElapsedMilliseconds}ms");

				logger.WriteLine($"CompleteHashtagCommand.Execute: " +
						$"{names.Count(n => n.IndexOf(word, System.StringComparison.OrdinalIgnoreCase) >= 0)} " +
						$"of {names.Length} names contain '{word}'");

					dialog = new CompleteHashtagDialog(word, names, recent);
				dialog.FormClosed += Dialog_FormClosed;

				var anchor = CaretLocator.Locate(windowHandle);
				var location = Screen.FromPoint(anchor.Location)
					.GetBoundedLocationNear(anchor, dialog.Size);

				logger.Debug($"CompleteHashtagCommand.Execute: showing dialog at {location}, " +
					$"Application.MessageLoop={Application.MessageLoop}");

				// setup is done; release the guard now, BEFORE calling RunModeless, since
				// that call may not return until the dialog closes (see comment above) -
				// dialog is already non-null by this point, so a repeated Alt+G from here
				// on correctly reaches the elevate branch above instead of bailing out here
				guard.Dispose();

				// CommandFactory.RunCore runs every command's Execute() inside Task.Run,
				// i.e. on a throwaway threadpool thread with no message loop of its own.
				// Calling RunModeless directly from there forces it into a slow, blocking
				// nested Application.Run for every single show. Marshaling onto
				// HotkeyManager's own persistent message-pump thread instead lets
				// RunModeless see an already-running loop and take its lightweight,
				// non-blocking Show() path - this call returns as soon as Show() does, it
				// does not wait for the dialog to close.
				HotkeyManager.InvokeOnMessageThread(() =>
				{
					logger.Debug("CompleteHashtagCommand.Execute: on message thread, " +
						$"Application.MessageLoop={Application.MessageLoop}");

				dialog.RunModeless(location, async (sender, e) =>
				{
						logger.Debug("CompleteHashtagCommand: RunModeless closedAction invoked, " +
							$"DialogResult={(sender as CompleteHashtagDialog)?.DialogResult}");

					var d = sender as CompleteHashtagDialog;
					if (d.DialogResult == DialogResult.OK)
					{
						try
						{
							await ApplyTag(d.SelectedTag);
						}
						catch (System.Exception exc)
						{
							// this callback runs detached from Execute()'s call stack, after
							// the dialog has already closed, so an unhandled exception here
							// would otherwise vanish silently instead of surfacing anywhere
							logger.WriteLine("CompleteHashtagCommand: error applying tag", exc);
						}
					}
				});
				});
			}
			finally
			{
				// guard.Dispose() here is redundant in the success path (already released
				// above); still needed to clear it if something threw during setup, before
				// that release ran - Dispose() is idempotent
				guard.Dispose();

				if (dialog is null)
				{
					// setup failed before the dialog could be created/shown, so
					// Dialog_FormClosed will never fire to release this
					pauseHandle?.Dispose();
					pauseHandle = null;
				}
			}
		}


		private async Task ApplyTag(string tag)
		{
			await using var one = new OneNote(out var page, out var ns);

			if (page is null)
			{
				logger.WriteLine("CompleteHashtagCommand.ApplyTag: no current page");
				return;
			}

			if (!ReplaceCaretWord(page, ns, tag))
			{
				ConsumeAdjoiningHash(page, ns);
				new PageEditor(page).InsertOrReplace(tag);
			}

			PlaceCaretAfterTag(page, ns, tag);

			using var indent = logger.Indent();
			logger.WriteLine($"applied hashtag '{tag}'");

			await one.Update(page);

			// reset focus to the OneNote window, as CommandPaletteCommand does, otherwise
			// the page update leaves the text cursor hidden
			Native.SwitchToThisWindow(one.WindowHandle, false);
		}


		// Leaves the completed tag unselected with the text cursor immediately after it,
		// represented in OneNote as an empty selected T run
		private static void PlaceCaretAfterTag(Page page, XNamespace ns, string tag)
		{
			var selected = page.Root.Descendants(ns + "T")
				.Where(e => e.Attributes("selected").Any(a => a.Value.Equals("all")))
				.ToList();

			if (selected.Count == 0)
			{
				return;
			}

			var last = selected[selected.Count - 1];
			if (last.GetCData()?.Value != tag)
			{
				// not the run we inserted; leave the selection as OneNote has it
				return;
			}

			foreach (var run in selected)
			{
				run.SetAttributeValue("selected", null);
			}

			last.AddAfterSelf(new XElement(ns + "T",
				new XAttribute("selected", "all"),
				new XCData(string.Empty)));
		}


		private void Dialog_FormClosed(object sender, System.EventArgs e)
		{
			if (dialog != null)
			{
				dialog.FormClosed -= Dialog_FormClosed;
				dialog.Dispose();
				dialog = null;
				pauseHandle?.Dispose();
				pauseHandle = null;
			}
		}


		/// <summary>
		/// Removes the word straddling the empty text cursor, following the same pattern as
		/// ApplyStyleCommand.StylizeWords, and replaces it with the given tag text.
		/// </summary>
		/// <returns>True if a word was found and replaced; otherwise false</returns>
		private static bool ReplaceCaretWord(Page page, XNamespace ns, string tag)
		{
			var selection = FindCaretSelection(page, ns);
			if (selection is null)
			{
				return false;
			}

			var (prev, next) = FindAdjoiningRuns(selection);
			if (prev is null && next is null)
			{
				return false;
			}

			var word = new StringBuilder();

			if (prev is not null)
			{
				word.Append(prev.ExtractLastWord(false, "-"));

				// '#' isn't a \w character so ExtractLastWord leaves a leading '#' behind
				// uneaten; consume it too or the replacement ends up doubled, e.g.
				// "#onemore" -> extracts "onemore", leaves "#" -> "##another"
				var cdata = prev.GetCData();
				var trimmed = cdata.Value.TrimEnd('#');
				if (trimmed.Length < cdata.Value.Length)
				{
					word.Insert(0, '#');
					cdata.Value = trimmed;
				}

				if (prev.GetCData().Value.Length == 0)
				{
					prev.Remove();
				}
			}

			if (next is not null)
			{
				word.Append(next.ExtractFirstWord(false, "-"));

				var cdata = next.GetCData();
				var trimmed = cdata.Value.TrimStart('#');
				if (trimmed.Length < cdata.Value.Length)
				{
					word.Append('#');
					cdata.Value = trimmed;
				}

				if (next.GetCData().Value.Length == 0)
				{
					next.Remove();
				}
			}

			if (word.Length == 0)
			{
				return false;
			}

			selection.DescendantNodes().OfType<XCData>()
				.First()
				.ReplaceWith(new XCData(tag));

			return true;
		}


		// A real (non-empty) selected run doesn't include an adjoining '#' left over from
		// an existing hashtag, e.g. selecting just "hashtag" out of "#hashtag" - since the
		// replacement tag text always supplies its own leading '#', that leftover would
		// otherwise double up as "##". This finds and consumes it, mirroring the same
		// TrimEnd('#') handling ReplaceCaretWord does for the empty-cursor case.
		private static void ConsumeAdjoiningHash(Page page, XNamespace ns)
		{
			var selected = page.Root.Descendants(ns + "T")
				.Where(e => e.Attributes("selected").Any(a => a.Value.Equals("all")))
				.ToList();

			if (selected.Count == 0)
			{
				return;
			}

			var first = selected[0];
			if (first.GetCData()?.Value.StartsWith("#") == true)
			{
				// selection already includes the '#' so there's nothing to consume
				return;
			}

			if (first.PreviousNode is XElement prev && prev.GetCData() is XCData cdata &&
				cdata.Value.EndsWith("#"))
			{
				// TrimEnd, not just the one trailing '#', in case the leftover is itself
				// a doubled "##" prefix
				var trimmed = cdata.Value.TrimEnd('#');
				if (trimmed.Length == 0)
				{
					prev.Remove();
				}
				else
				{
					cdata.Value = trimmed;
				}
			}
		}


		// finds the empty-CDATA T run marking the text cursor position
		private static XElement FindCaretSelection(Page page, XNamespace ns)
		{
			var selection = page.Root.Descendants(ns + "T")
				.FirstOrDefault(e => e.Attributes("selected").Any(a => a.Value.Equals("all")));

			if (selection is null)
			{
				return null;
			}

			var cdata = selection.GetCData();
			return cdata is not null && cdata.IsEmpty() ? selection : null;
		}


		// finds the sibling T runs adjoining the cursor that are part of the same word,
		// i.e. not separated from the cursor by whitespace
		private static (XElement prev, XElement next) FindAdjoiningRuns(XElement selection)
		{
			var prev = selection.PreviousNode as XElement;
			if (prev is not null && prev.GetCData().EndsWithWhitespace())
			{
				prev = null;
			}

			var next = selection.NextNode as XElement;
			if (next is not null && next.GetCData().StartsWithWhitespace())
			{
				next = null;
			}

			return (prev, next);
		}
	}
}
