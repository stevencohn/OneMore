//************************************************************************************************
// Copyright © 2022 Steven M Cohn. All rights reserved.
//************************************************************************************************

#pragma warning disable CS3003 // Type is not CLS-compliant

namespace River.OneMoreAddIn.Commands
{
	using System;
	using System.Threading.Tasks;
	using Resx = River.OneMoreAddIn.Properties.Resources;


	internal enum ImportWebTarget
	{
		Append,
		NewPage,
		ChildPage
	}


	internal partial class ImportWebDialog : UI.MoreForm
	{
		public ImportWebDialog()
		{
			InitializeComponent();

			if (NeedsLocalizing())
			{
				Text = Resx.ImportWebDialog_Text;

				Localize(new string[]
				{
					"addressLabel",
					"newPageButton",
					"newChildButton",
					"appendButton",
					"okButton=word_OK",
					"cancelButton=word_Cancel"
				});
			}
		}


		public string Address => addressBox.Text;


		public bool ImportImages => imagesBox.Checked;


		public ImportWebTarget Target
		{
			get
			{
				if (appendButton.Checked) return ImportWebTarget.Append;
				if (newChildButton.Checked) return ImportWebTarget.ChildPage;
				return ImportWebTarget.NewPage;
			}
		}


		private async void ImportWebDialog_Load(object sender, EventArgs e)
		{
			var text = await ClipboardProvider.GetText();
			if (Uri.IsWellFormedUriString(text, UriKind.Absolute))
			{
				addressBox.Text = text;
			}

			await DisableTargetsWithoutPage();
		}


		// Reading the current page calls into OneNote, which can block if OneNote is hung, so
		// do it on a worker thread rather than in the constructor on the UI thread.
		private async Task DisableTargetsWithoutPage()
		{
			try
			{
				var hasPage = await Task.Run(async () =>
				{
					await using var one = new OneNote(out var page, out _);
					return page is not null;
				});

				if (!hasPage && !IsDisposed)
				{
					newChildButton.Enabled = false;
					appendButton.Enabled = false;
				}
			}
			catch (Exception exc)
			{
				// this is a courtesy and must never stop the dialog from opening
				Logger.Current.WriteLine("could not determine whether a page is open", exc);
			}
		}


		private void ConfirmAddress(object sender, EventArgs e)
		{
			okButton.Enabled = Uri.IsWellFormedUriString(addressBox.Text.Trim(), UriKind.Absolute);
		}
	}
}
