//************************************************************************************************
// Copyright © 2026 Steven M Cohn. All rights reserved.
//************************************************************************************************

namespace River.OneMoreAddIn.Commands
{
	using System;
	using System.Text.RegularExpressions;
	using System.Web;
	using System.Windows.Forms;
	using River.OneMoreAddIn.UI;
	using Resx = Properties.Resources;


	internal enum EmbedFormat { Formatted, PlainText }
	internal enum EmbedStyle { Normal, Italic, Gray, Quote, Citation }


	internal partial class EmbedDialog : MoreForm
	{
		private readonly string clipboardSourceId;
		private readonly string clipboardSourcePath;
		private readonly string clipboardObjectId;
		private readonly string clipboardPreviewText;


		public EmbedDialog(
			string sourcePath, string targetPath, string bookmarkText = null,
			string clipboardSourceId = null, string clipboardSourcePath = null,
			string clipboardObjectId = null, string clipboardPreviewText = null,
			bool isBookmark = true)
		{
			InitializeComponent();

			this.clipboardSourceId = clipboardSourceId;
			this.clipboardSourcePath = clipboardSourcePath;
			this.clipboardObjectId = clipboardObjectId;
			this.clipboardPreviewText = clipboardPreviewText;

			sourceNameLabel.Text = sourcePath;
			targetNameLabel.Text = targetPath;

			if (bookmarkText != null)
			{
				beginTagLabel.Visible = false;
				beginTagBox.Visible = false;
				endTagLabel.Visible = false;
				endTagBox.Visible = false;
				noteLabel.Visible = false;
				SetPreviewLabel(isBookmark);
				bookmarkLabel.Visible = true;
				bookmarkTextLabel.Text = FormatPreview(bookmarkText);
				bookmarkTextLabel.Visible = true;
				useClipboardLink.Visible = clipboardSourceId != null;
			}
			else
			{
				SetNote(null, null);
			}

			// only a paragraph reference has sub-paragraphs that can be isolated
			subParagraphsCheck.Enabled = bookmarkText != null;

			if (NeedsLocalizing())
			{
				Text = Resx.EmbedDialog_Title;

				Localize(new string[]
				{
					"sourceLabel=word_Source",
					"targetLabel=word_Target",
					"beginTagLabel",
					"endTagLabel",
					"useClipboardLink",
					"formatLabel=word_Format",
					"formattedRadio",
					"plaintextRadio",
					"styleLabel",
					"styleBox",
					"indentCheck",
					"subParagraphsCheck",
					"okButton=word_OK",
					"cancelButton=word_Cancel"
				});
			}
		}


		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			FitValueLabels();
		}


		public bool Indent => indentCheck.Checked;


		public bool BookmarkCleared { get; private set; }


		public string OverrideSourceId { get; private set; }


		public string OverrideObjectId { get; private set; }


		public string BeginTag => beginTagBox.Text.Trim();


		public string EndTag => endTagBox.Text.Trim();


		public EmbedFormat Format =>
			formattedRadio.Checked ? EmbedFormat.Formatted : EmbedFormat.PlainText;


		public EmbedStyle Style => (EmbedStyle)styleBox.SelectedIndex;


		public bool SubParagraphsOnly => subParagraphsCheck.Enabled && subParagraphsCheck.Checked;


		// At 96 DPI the fixed-size (non-AutoSize) value labels are scaled twice, leaving them
		// shorter than one line of text (e.g. 8px tall for 13px text) so the text is cropped.
		// Size them from their font and the dialog width instead of the designer values.
		private void FitValueLabels()
		{
			var right = ClientSize.Width - Padding.Right;

			foreach (var c in new Control[]
			{
				sourceNameLabel, targetNameLabel, noteLabel, bookmarkTextLabel
			})
			{
				var height = TextRenderer.MeasureText("Wg", c.Font).Height;
				if (c is RichTextBox)
				{
					height += 4; // room for the text box's own inset
				}

				c.Height = Math.Max(c.Height, height);
				c.Width = Math.Max(c.Width, right - c.Left);
			}
		}


		private void ToggleStyle(object sender, EventArgs e)
		{
			stylePanel.Visible = plaintextRadio.Checked;
		}


		private async void SourceNameLinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
		{
			// The ribbon command thread is MTA; the native QuickFiling dialog (and its
			// async OnDialogClosed callback) requires a genuine STA thread to avoid
			// hanging the COM surrogate, so this must be routed through SingleThreaded,
			// matching QuickNotesSheet.SelectNotebook.
			await SingleThreaded.Invoke(async () =>
			{
				// SelectLocation shows the native QuickFiling dialog and returns immediately;
				// this OneNote instance is only needed to launch it. The callback opens its
				// own fresh instance.
				await using var one = new OneNote();
				one.SelectLocation(
					Resx.EmbedCommand_Select,
					Resx.EmbedCommand_SelectIntro,
					OneNote.Scope.Pages,
					async (sourceId) =>
					{
						if (string.IsNullOrEmpty(sourceId))
						{
							return;
						}

						await using var o = new OneNote();
						var info = await o.GetPageInfo(sourceId);
						var path = EmbedCommand.FormatPath(info?.Path) ?? sourceId;

						ApplyOverrideSource(sourceId, path);
					},
					leaf: true);
			});
		}


		private void UseClipboardLink(object sender, LinkLabelLinkClickedEventArgs e)
		{
			ApplyOverrideSource(clipboardSourceId, clipboardSourcePath, clipboardObjectId, clipboardPreviewText);
		}


		/// <summary>
		/// Sets the wording of the preview section's caption. A real Bookmark (created via
		/// BookmarkCommand) says "Bookmark"; a paragraph inferred from a clipboard object-id
		/// link says "Paragraph" instead, so the dialog never implies a bookmark exists when
		/// none was ever created.
		/// </summary>
		private void SetPreviewLabel(bool isBookmark)
		{
			bookmarkLabel.Text = isBookmark
				? Resx.EmbedDialog_bookmarkLabel_Text
				: Resx.EmbedDialog_paragraphLabel_Text;
		}


		private void ApplyOverrideSource(
			string sourceId, string sourcePath, string objectId = null, string previewText = null)
		{
			// the picker callback can arrive on the dedicated STA thread spun up by
			// SingleThreaded rather than this dialog's own thread
			if (InvokeRequired)
			{
				BeginInvoke(new Action(() => ApplyOverrideSource(sourceId, sourcePath, objectId, previewText)));
				return;
			}

			OverrideSourceId = sourceId;
			OverrideObjectId = objectId;
			sourceNameLabel.Text = sourcePath;

			if (!string.IsNullOrEmpty(objectId))
			{
				// the override source is itself a paragraph link, not a real bookmark;
				// stay in (or switch into) paragraph mode rather than prompting for
				// begin/end tags
				BookmarkCleared = false;

				var text = previewText ?? sourcePath;
				SetPreviewLabel(isBookmark: false);
				bookmarkLabel.Visible = true;
				bookmarkTextLabel.Text = FormatPreview(text);
				bookmarkTextLabel.Visible = true;
				useClipboardLink.Visible = false;
				subParagraphsCheck.Enabled = true;

				beginTagLabel.Visible = false;
				beginTagBox.Visible = false;
				endTagLabel.Visible = false;
				endTagBox.Visible = false;
				noteLabel.Visible = false;
			}
			else if (bookmarkLabel.Visible)
			{
				BookmarkCleared = true;

				bookmarkLabel.Visible = false;
				bookmarkTextLabel.Visible = false;
				useClipboardLink.Visible = false;
				subParagraphsCheck.Enabled = false;

				beginTagLabel.Visible = true;
				beginTagBox.Visible = true;
				endTagLabel.Visible = true;
				endTagBox.Visible = true;
				noteLabel.Visible = true;

				SetNote(null, null);
			}
		}


		/// <summary>
		/// The paragraph text comes from page XML so markup characters such as &lt; and &gt;
		/// arrive as HTML entities; decode them before truncating for display.
		/// </summary>
		private static string FormatPreview(string text)
		{
			// text can be encoded more than once (e.g. "&amp;#128308;" -> "&#128308;" -> glyph),
			// so decode until stable, bounded in case the content is pathological
			for (var i = 0; i < 3; i++)
			{
				// HtmlDecode doesn't decode numeric entities beyond the BMP (e.g. emoji such
				// as &#128308;), so convert those ourselves first
				var decoded = HttpUtility.HtmlDecode(NumericEntity.Replace(text, DecodeEntity));
				if (decoded == text)
				{
					break;
				}

				text = decoded;
			}

			return text.Length > 50 ? text.Substring(0, 50) + "..." : text;
		}


		private static readonly Regex NumericEntity =
			new(@"&#(?:(?<dec>\d+)|[xX](?<hex>[0-9a-fA-F]+));", RegexOptions.Compiled);

		private static string DecodeEntity(Match match)
		{
			var ok = match.Groups["dec"].Success
				? int.TryParse(match.Groups["dec"].Value, out var cp)
				: int.TryParse(match.Groups["hex"].Value,
					System.Globalization.NumberStyles.HexNumber,
					System.Globalization.CultureInfo.InvariantCulture, out cp);

			// leave invalid or surrogate/out-of-range values untouched
			return ok && cp > 0 && cp <= 0x10FFFF && (cp < 0xD800 || cp > 0xDFFF)
				? char.ConvertFromUtf32(cp)
				: match.Value;
		}


		private void SetNote(object sender, EventArgs e)
		{
			var beginTag = beginTagBox.Text.Trim();
			var endTag = endTagBox.Text.Trim();

			if (beginTag.Length == 0 && endTag.Length == 0)
			{
				noteLabel.Text = Resx.EmbedDialog_noteLabel_FullPage;
			}
			else if (beginTag.Length > 0 && endTag.Length > 0)
			{
				noteLabel.Text = string.Format(Resx.EmbedDialog_noteLabel_Between, beginTag, endTag);
			}
			else if (beginTag.Length > 0)
			{
				noteLabel.Text = string.Format(Resx.EmbedDialog_noteLabel_After, beginTag);
			}
			else
			{
				noteLabel.Text = string.Format(Resx.EmbedDialog_noteLabel_Before, endTag);
			}
		}
	}
}
