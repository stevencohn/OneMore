//************************************************************************************************
// Copyright © 2020 Steven M Cohn. All rights reserved.
//************************************************************************************************

namespace River.OneMoreAddIn.Commands
{
	using River.OneMoreAddIn.Helpers.Office;
	using River.OneMoreAddIn.Models;
	using River.OneMoreAddIn.Settings;
	using River.OneMoreAddIn.UI;
	using System;
	using System.Drawing;
	using System.IO;
	using System.Threading;
	using System.Threading.Tasks;
	using System.Windows.Forms;
	using System.Xml.Linq;
	using Windows.Data.Pdf;
	using Windows.Storage;
	using Windows.Storage.Streams;


	/// <summary>
	/// Import Word (.docx), PowerPoint (.pptx), Markdown (.md), OneNote (.one), Text (.txt), or
	/// XML (.xml) by either appending content to the current page or creating a new page.
	/// Additionally, for PowerPoint, each slide can be imported into its own page so you could
	/// use OneNote as a PowerPoint presenter by entering full screen mode and using Ctrl-PgDn to
	/// move to the next slide.
	/// </summary>
	/// <remarks>
	/// You can import multiple Word, PowerPoint, Markdown, or Text files by using a wildcard in
	/// the name, for example C:\docs\January*.md.Each file will be imported as a separate page;
	/// the Append option is not available when importing using wildcards.
	/// </remarks>
	internal class ImportCommand : Command
	{
		private const uint DefaultWidth = 600;
		private const int MaxTimeout = 15;

		// seconds allowed per PDF file; rasterizing pages is slow for large documents
		private const int PdfTimeout = 60;

		private ProgressDialog progress;


		public ImportCommand()
		{
		}


		public override async Task Execute(params object[] args)
		{
			using var dialog = new ImportDialog();

			if (dialog.ShowDialog(owner) != DialogResult.OK)
			{
				return;
			}

			switch (dialog.Format)
			{
				case ImportDialog.Formats.Word:
					ImportWord(dialog.FilePath, dialog.AppendToPage);
					break;

				case ImportDialog.Formats.PowerPoint:
					ImportPowerPoint(dialog.FilePath, dialog.AppendToPage, dialog.CreateSection);
					break;

				case ImportDialog.Formats.Xml:
					if (!await ImportXml(dialog.FilePath))
					{
						MoreMessageBox.ShowErrorWithLogLink(
							owner, "Could not import. See log file for details");
					}
					break;

				case ImportDialog.Formats.OneNote:
					if (!await ImportOneNote(dialog.FilePath))
					{
						MoreMessageBox.ShowErrorWithLogLink(
							owner, "Could not import. See log file for details");
					}
					break;

				case ImportDialog.Formats.Markdown:
					await ImportMarkdown(dialog.FilePath);
					break;

				case ImportDialog.Formats.Text:
					await ImportText(dialog.FilePath);
					break;

				case ImportDialog.Formats.Pdf:
					ImportPdf(dialog.FilePath, dialog.AppendToPage);
					break;
			}
		}


		/// <summary>
		/// Presents the ProgressDialog and invokes the given action. The work can be cancelled
		/// by the user or when a specified timeout expires.
		/// </summary>
		/// <param name="timeout">The time is seconds before the work is cancelled</param>
		/// <param name="path">The file path to action</param>
		/// <param name="action">The action to execute</param>
		/// <returns></returns>
		internal bool RunWithProgress(int timeout, string path, Func<CancellationToken, Task<bool>> action)
		{
			using (progress = new ProgressDialog(timeout))
			{
				progress.SetMessage($"Importing {path}...");

				var result = progress.ShowTimedDialog(
					async (progDialog, token) =>
					{
						try
						{
							await action(token);
						}
						catch (Exception exc)
						{
							logger.WriteLine("error importing", exc);
							return false;
						}
						await Task.Yield();
						return !token.IsCancellationRequested;
					});

				return result == DialogResult.OK;
			}
		}


		// = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = =
		// Word...

		private void ImportWord(string filepath, bool append)
		{
			if (!Office.IsInstalled("Word"))
			{
				ShowError("Word is not installed");
			}

			string[] files;
			int timeout = MaxTimeout;

			if (PathHelper.HasWildFileName(filepath))
			{
				files = Directory.GetFiles(Path.GetDirectoryName(filepath), Path.GetFileName(filepath));
				timeout = 10 + (files.Length * 4);
			}
			else
			{
				files = new string[] { filepath };
			}

			logger.StartClock();

			var good = 0;

			var completed = RunWithProgress(timeout, filepath, async (token) =>
			{
				foreach (var file in files)
				{
					if (token.IsCancellationRequested)
					{
						break;
					}

					if (await ImportWordFile(file, append, token))
					{
						good++;
					}
				}

				return !token.IsCancellationRequested;
			});

			if (completed)
			{
				logger.WriteTime($"imported {good} of {files.Length} word file(s)");
			}
			else
			{
				logger.WriteTime($"importing word files cancelled; {good} of {files.Length} completed");
			}
		}


		internal async Task<bool> ImportWordFile(
			string filepath, bool append, CancellationToken token, string sectionId = null)
		{
			progress?.SetMessage($"Importing {filepath}...");

			string html;

			try
			{
				// do not use single-line using here!!
				using (var word = new Word())
				{
					html = word.ConvertFileToHtml(filepath);
				}
			}
			catch (Exception exc)
			{
				logger.WriteLine($"error converting {filepath} to HTML", exc);
				return false;
			}

			if (token.IsCancellationRequested)
			{
				logger.WriteLine("WordImporter cancelled");
				return false;
			}

			if (append)
			{
				try
				{
					await using var one = new OneNote(out var page, out _);
					page.AddHtmlContent(html);
					await one.Update(page);
				}
				catch (Exception exc)
				{
					logger.WriteLine($"error appending {filepath} to current page", exc);
					return false;
				}
			}
			else
			{
				try
				{
					await using var one = new OneNote();
					one.CreatePage(sectionId ?? one.CurrentSectionId, out var pageId);
					var page = await one.GetPage(pageId);

					page.Title = Path.GetFileName(filepath);
					page.AddHtmlContent(html);
					await one.Update(page);
					await one.NavigateTo(page.PageId);
				}
				catch (Exception exc)
				{
					logger.WriteLine($"error creating page for {filepath}", exc);
					return false;
				}
			}

			return true;
		}


		// = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = =
		// Powerpoint...

		private void ImportPowerPoint(string filepath, bool append, bool split)
		{
			if (!Office.IsInstalled("Powerpoint"))
			{
				ShowError("PowerPoint is not installed");
			}

			string[] files;
			int timeout = MaxTimeout;

			if (PathHelper.HasWildFileName(filepath))
			{
				files = Directory.GetFiles(Path.GetDirectoryName(filepath), Path.GetFileName(filepath));
				timeout = 10 + (files.Length * 4);
			}
			else
			{
				files = new string[] { filepath };
			}

			logger.StartClock();

			int good = 0;

			var completed = RunWithProgress(timeout, filepath, async (token) =>
			{
				foreach (var file in files)
				{
					if (token.IsCancellationRequested)
					{
						break;
					}

					if (await ImportPowerPointFile(file, append, split, token))
					{
						good++;
					}
				}

				return !token.IsCancellationRequested;
			});

			if (completed)
			{
				logger.WriteTime($"imported {good} of {files.Length} powerpoint file(s)");
			}
			else
			{
				logger.WriteTime($"importing powerpoint files cancelled; {good} of {files.Length} completed");
			}
		}


		internal async Task<bool> ImportPowerPointFile(
			string filepath, bool append, bool split, CancellationToken token, string sectionId = null)
		{
			progress?.SetMessage($"Importing {filepath}...");

			// PowerPoint is opened with WithWindow=msoFalse (windowless automation). If its
			// using-scope extends across the OneNote awaits below, the Application RCW can
			// detach before Dispose runs and power.Quit() throws InvalidComObjectException.
			// Scope it tightly so PowerPoint quits before any async work begins.
			string outpath;
			using (var powerpoint = new PowerPoint())
			{
				outpath = powerpoint.ConvertFileToImages(filepath);
			}

			if (outpath == null)
			{
				logger.WriteLine($"failed to create output path {filepath}");
				return false;
			}

			if (token.IsCancellationRequested)
			{
				logger.WriteLine("PowerPointImporter cancelled");
				return false;
			}

			if (split)
			{
				try
				{
					await using var one = new OneNote();
					var section = await one.CreateSection(Path.GetFileNameWithoutExtension(filepath));
					var newSectionId = section.Attribute("ID").Value;
					var ns = one.GetNamespace(section);

					await one.NavigateTo(newSectionId);

					int i = 1;
					foreach (var file in Directory.GetFiles(outpath, "*.jpg"))
					{
						one.CreatePage(newSectionId, out var pageId);
						var page = await one.GetPage(pageId);
						page.Title = $"Slide {i}";
						var container = page.EnsureContentContainer();

						EmbedImage(container, ns, file);

						await one.Update(page);

						i++;
					}

					logger.WriteLine("created section");
				}
				catch (Exception exc)
				{
					logger.WriteLine($"error importing and splitting {filepath}", exc);
					return false;
				}
			}
			else
			{
				try
				{
					await using var one = new OneNote();
					Page page;
					if (append)
					{
						page = await one.GetPage();
					}
					else
					{
						one.CreatePage(sectionId ?? one.CurrentSectionId, out var pageId);
						page = await one.GetPage(pageId);
						page.Title = Path.GetFileName(filepath);
					}

					var container = page.EnsureContentContainer();

					foreach (var file in Directory.GetFiles(outpath, "*.jpg"))
					{
						using var image = Image.FromFile(file);
						EmbedImage(container, page.Namespace, file);
					}

					await one.Update(page);

					if (!append)
					{
						await one.NavigateTo(page.PageId);
					}
				}
				catch (Exception exc)
				{
					logger.WriteLine($"error importing {filepath}", exc);
					return false;
				}
			}

			try
			{
				Directory.Delete(outpath, true);
			}
			catch (Exception exc)
			{
				logger.WriteLine($"error cleaning up {outpath}, but continuing", exc);
			}

			return true;
		}


		private static void EmbedImage(XElement container, XNamespace ns, string filepath)
		{
			using var image = Image.FromFile(filepath);

			container.Add(
				new XElement(ns + "OE",
					new XElement(ns + "Image",
						new XElement(ns + "Size",
							new XAttribute("width", $"{image.Width:00}"),
							new XAttribute("height", $"{image.Height:00}"),
							new XAttribute("isSetByUser", "true")),
						new XElement(ns + "Data", image.ToBase64String())
					)),
				new XElement(ns + "OE",
					new XElement(ns + "T", new XCData(string.Empty))
					)
				);
		}


		// = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = =
		// PDF...

		private void ImportPdf(string filepath, bool append)
		{
			string[] files;
			int timeout = PdfTimeout;

			if (PathHelper.HasWildFileName(filepath))
			{
				files = Directory.GetFiles(Path.GetDirectoryName(filepath), Path.GetFileName(filepath));
				timeout = 10 + (files.Length * PdfTimeout);
			}
			else
			{
				files = new string[] { filepath };
			}

			logger.StartClock();

			var good = 0;

			var completed = RunWithProgress(timeout, filepath, async (token) =>
			{
				foreach (var file in files)
				{
					if (token.IsCancellationRequested)
					{
						logger.WriteLine("PdfImporter cancelled");
						break;
					}

					if (await ImportPdfFile(file, append, token))
					{
						good++;
					}

					// OneNote needs a moment to calm down...
					await Task.Delay(300);
				}

				return !token.IsCancellationRequested;
			});

			if (completed)
			{
				logger.WriteTime($"imported {good} of {files.Length} pdf file(s)");
			}
			else
			{
				logger.WriteTime($"importing pdf files cancelled; {good} of {files.Length} completed");
			}
		}


		internal async Task<bool> ImportPdfFile(
			string filepath, bool append, CancellationToken token, string sectionId = null)
		{
			progress?.SetMessage($"Importing {filepath}...");

			Page page;

			// keep this using block or the StorageFile/PdfDocument context will corrupt it
			await using (var one = new OneNote())
			{
				if (append)
				{
					page = await one.GetPage();
				}
				else
				{
					one.CreatePage(sectionId ?? one.CurrentSectionId, out var pageId);
					page = await one.GetPage(pageId);
					page.Title = Path.GetFileName(filepath);
				}
			}

			var container = page.EnsureContentContainer();

			PdfDocument doc;

			try
			{
				var file = await StorageFile.GetFileFromPathAsync(filepath);
				doc = await PdfDocument.LoadFromFileAsync(file);
			}
			catch (Exception exc)
			{
				logger.WriteLine($"error reading pdf {filepath}", exc);
				return false;
			}

			// Convert physical pixels to device independent pixel DestinationWidth
			var options = new PdfPageRenderOptions
			{
				DestinationWidth = (uint)(new SettingsProvider()
					.GetCollection(nameof(FileImportSheet))
					.Get("width", DefaultWidth)
					*
					Scaling.GetScalingFactors().Item1)
			};

			if (token.IsCancellationRequested)
			{
				logger.WriteLine($"import cancelled before rasterizing; deleting page for {filepath}");
				await using var one = new OneNote();
				one.DeleteHierarchy(page.PageId);
				return false;
			}

			try
			{
				for (int i = 0; i < doc.PageCount; i++)
				{
					// do not Increment here; the progress bar is the timeout clock and
					// advancing it per page would trigger a premature timeout
					progress?.SetMessage($"Rasterizing image {i} of {doc.PageCount}");

					//logger.WriteLine($"rasterizing page {i}");
					var pdfpage = doc.GetPage((uint)i);

					using var stream = new InMemoryRandomAccessStream();
					await pdfpage.RenderToStreamAsync(stream, options);

					using var image = new Bitmap(stream.AsStream());

					var data = Convert.ToBase64String(
						(byte[])new ImageConverter().ConvertTo(image, typeof(byte[]))
						);

					container.Add(new XElement(page.Namespace + "OE",
						new XElement(page.Namespace + "Image",
							new XAttribute("format", "png"),
							new XElement(page.Namespace + "Size",
								new XAttribute("width", $"{image.Width}.0"),
								new XAttribute("height", $"{image.Height}.0")),
							new XElement(page.Namespace + "Data", data)
						)),
						new Paragraph(page.Namespace, " ")
					);
				}
			}
			catch (Exception exc)
			{
				logger.WriteLine($"error rasterizing pdf {filepath}", exc);
				return false;
			}

			if (token.IsCancellationRequested)
			{
				logger.WriteLine($"import cancelled after rasterizing; deleting page for {filepath}");
				await using var one = new OneNote();
				one.DeleteHierarchy(page.PageId);
				return false;
			}

			// keep this using block or the StorageFile/PdfDocument context will corrupt it
			await using (var one = new OneNote())
			{
				await one.Update(page);

				if (!append)
				{
					await one.NavigateTo(page.PageId);
				}
			}

			return true;
		}


		// = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = =
		// Markdown...

		private async Task ImportMarkdown(string filepath)
		{
			logger.StartClock();

			if (!PathHelper.HasWildFileName(filepath))
			{
				await ImportMarkdownFile(filepath, default);
				logger.WriteTime("markdown file imported");
				return;
			}

			var files = Directory.GetFiles(Path.GetDirectoryName(filepath), Path.GetFileName(filepath));
			var timeout = 10 + (files.Length * 3);

			var good = 0;

			var completed = RunWithProgress(timeout, filepath, async (token) =>
			{
				foreach (var file in files)
				{
					if (token.IsCancellationRequested)
					{
						break;
					}

					if (await ImportMarkdownFile(file, token))
					{
						good++;
					}
				}

				return !token.IsCancellationRequested;
			});

			if (completed)
			{
				logger.WriteTime($"imported {good} of {files.Length} markdown file(s)");
			}
			else
			{
				logger.WriteTime($"importing markdown files cancelled; {good} of {files.Length} completed");
			}
		}


		internal async Task<bool> ImportMarkdownFile(
			string filepath, CancellationToken token, string sectionId = null)
		{
			try
			{
				progress?.SetMessage($"Importing {filepath}...");

				logger.WriteLine($"importing markdown {filepath}");
				var text = File.ReadAllText(filepath);

				if (token != default && token.IsCancellationRequested)
				{
					logger.WriteLine("import markdown cancelled");
					return false;
				}

				// render HTML...

				var body = OneMoreDig.ConvertMarkdownToHtml(filepath, text);

				// create new page...

				if (!string.IsNullOrEmpty(body))
				{
					await using var one = new OneNote();
					one.CreatePage(sectionId ?? one.CurrentSectionId, out var pageId);

					var page = await one.GetPage(pageId, OneNote.PageDetail.Basic);
					var ns = page.Namespace;

					page.Title = Path.GetFileNameWithoutExtension(filepath);

					var container = page.EnsureContentContainer();

					container.Add(new XElement(ns + "HTMLBlock",
						new XElement(ns + "Data",
							new XCData($"<html><body>{body}</body></html>")
							)
						));

					var converter = new MarkdownConverter(page);
					converter.RewriteHeadings();

					//logger.WriteLine($"saving...");
					//logger.WriteLine(page.Root);

					await one.Update(page);

					// Pass 2, cleanup...

					// find and convert headers based on styles
					page = await one.GetPage(pageId, OneNote.PageDetail.Basic);

					converter = new MarkdownConverter(page);
					converter.RewriteHeadings();
					converter.RewriteTodo();
					converter.RewriteCode();
					converter.RewriteInlineCode();
					converter.RewriteListMarkers();
					converter.RewriteMath();

					//logger.WriteLine($"updating...");
					//logger.WriteLine(page.Root);

					await one.Update(page);

					await one.NavigateTo(pageId);
				}
			}
			catch (Exception exc)
			{
				logger.WriteLine($"error importing {filepath}", exc);
				return false;
			}

			return true;
		}


		// = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = =
		// Text...

		private async Task ImportText(string filepath)
		{
			logger.StartClock();

			if (!PathHelper.HasWildFileName(filepath))
			{
				await ImportTextFile(filepath, default);
				logger.WriteTime("text file imported");
				return;
			}

			var files = Directory.GetFiles(Path.GetDirectoryName(filepath), Path.GetFileName(filepath));
			var timeout = 10 + (files.Length * 3);

			var good = 0;

			var completed = RunWithProgress(timeout, filepath, async (token) =>
			{
				foreach (var file in files)
				{
					if (token.IsCancellationRequested)
					{
						break;
					}

					if (await ImportTextFile(file, token))
					{
						good++;
					}
				}

				return !token.IsCancellationRequested;
			});

			if (completed)
			{
				logger.WriteTime($"imported {good} of {files.Length} text file(s)");
			}
			else
			{
				logger.WriteTime($"importing text files cancelled; {good} of {files.Length} completed");
			}
		}


		internal async Task<bool> ImportTextFile(
			string filepath, CancellationToken token, string sectionId = null)
		{
			try
			{
				progress?.SetMessage($"Importing {filepath}...");

				logger.WriteLine($"importing text {filepath}");
				var lines = File.ReadAllLines(filepath);

				if (token != default && token.IsCancellationRequested)
				{
					logger.WriteLine("import text cancelled");
					return false;
				}

				await using var one = new OneNote();
				one.CreatePage(sectionId ?? one.CurrentSectionId, out var pageId);

				var page = await one.GetPage(pageId, OneNote.PageDetail.Basic);
				var ns = page.Namespace;

				page.Title = Path.GetFileNameWithoutExtension(filepath);

				var container = page.EnsureContentContainer();

				foreach (var line in lines)
				{
					// escape XML-significant characters so verbatim text such as "<tag>" or
					// "A & B" is displayed literally rather than being interpreted as markup
					// when OneNote parses the T element's CDATA content as HTML
					var text = System.Web.HttpUtility.HtmlEncode(line.StripInvalidXmlChars());
					container.Add(new Paragraph(ns, text));
				}

				await one.Update(page);
				await one.NavigateTo(pageId);
			}
			catch (Exception exc)
			{
				logger.WriteLine($"error importing {filepath}", exc);
				return false;
			}

			return true;
		}


		// = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = =
		// XML...

		internal async Task<bool> ImportXml(string filepath, string sectionId = null)
		{
			try
			{
				// load page-from-file
				var template = new Page(XElement.Load(filepath));

				await using var one = new OneNote();
				one.CreatePage(sectionId ?? one.CurrentSectionId, out var pageId);

				// remove any objectID values and let OneNote generate new IDs
				template.Root.Descendants().Attributes("objectID").Remove();

				// set the page ID to the new page's ID
				template.Root.Attribute("ID").Value = pageId;

				if (string.IsNullOrEmpty(template.Title))
				{
					template.Title = Path.GetFileNameWithoutExtension(filepath);
				}

				await one.Update(template);
				await one.NavigateTo(pageId);
				return true;
			}
			catch (Exception exc)
			{
				logger.WriteLine(exc);
				return false;
			}
		}


		// = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = = =
		// OneNote...

		internal async Task<bool> ImportOneNote(string filepath, string sectionId = null)
		{
			try
			{
				await using var one = new OneNote();
				var pageId = await one.Import(filepath, sectionId);

				if (!string.IsNullOrEmpty(pageId))
				{
					await one.NavigateTo(pageId);
					return true;
				}

				return false;
			}
			catch (Exception exc)
			{
				logger.WriteLine(exc);
				return false;
			}
		}
	}
}
