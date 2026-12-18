//************************************************************************************************
// Copyright © 2025 Steven M Cohn. All rights reserved.
//************************************************************************************************

#pragma warning disable CS3003 // Type is not CLS-compliant

namespace River.OneMoreAddIn.Commands
{
	using System;
	using System.Threading;
	using System.Threading.Tasks;
	using System.Windows.Forms;
	using Resx = Properties.Resources;


	internal partial class OpenFolderDialog : UI.MoreForm
	{
		private string backupFolder;


		public OpenFolderDialog()
		{
			InitializeComponent();

			if (NeedsLocalizing())
			{
				Text = Resx.OpenFolderDialog_Text;

				Localize(new string[]
				{
					"folderLabel=word_Folder",
					"editBox",
					"okButton=word_OK",
					"cancelButton=word_Cancel"
				});
			}

			pathBox.Text = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
		}


		protected override async void OnLoad(EventArgs e)
		{
			base.OnLoad(e);

			// asking OneNote for its backup folder can block if OneNote is hung, so do it on a
			// worker thread rather than in the constructor on the UI thread
			try
			{
				backupFolder = await Task.Run(() =>
				{
					using var one = new OneNote();
					var (backup, _, _) = one.GetFolders();
					return backup;
				});

				if (!IsDisposed)
				{
					// the path may be in the backup folder, which is now known
					ChangePath(this, EventArgs.Empty);
				}
			}
			catch (Exception exc)
			{
				Logger.Current.WriteLine("could not determine the OneNote backup folder", exc);
			}
		}


		public string FolderPath => pathBox.Text;


		public bool RemoveTimestamps => editBox.Checked;


		private void ChangePath(object sender, EventArgs e)
		{
			var path = pathBox.Text.Trim();
			var exists = path.Length > 0 && System.IO.Directory.Exists(path);

			okButton.Enabled = exists;

			if (exists &&
				backupFolder != null &&
				path.StartsWith(backupFolder, StringComparison.OrdinalIgnoreCase))
			{
				editBox.Checked = false;
				editBox.Enabled = false;
				okButton.Enabled = false;
			}
			else
			{
				editBox.Enabled = true;
				okButton.Enabled = true;
			}
		}


		private void BrowseFolders(object sender, EventArgs e)
		{
			try
			{
				string path = pathBox.Text;

				// FolderBrowserDialog must run in an STA thread
				var thread = new Thread(() =>
				{
					using var dialog = new FolderBrowserDialog()
					{
						Description = Resx.OpenFolderDialog_Text,
						SelectedPath = path
					};

					// cannot use owner parameter here or it will hang! cross-threading
					if (dialog.ShowDialog(/* leave empty */) == DialogResult.OK)
					{
						path = dialog.SelectedPath;
					}
				})
				{
					Name = $"{nameof(ExportDialog)}Thread"
				};

				thread.SetApartmentState(ApartmentState.STA);
				thread.IsBackground = true;
				thread.Start();
				thread.Join();

				pathBox.Text = path;

			}
			catch (Exception exc)
			{
				logger.WriteLine("error running FolderBrowserDialog", exc);
			}
		}
	}
}
