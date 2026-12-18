//************************************************************************************************
// Copyright © 2023 Steven M. Cohn. All Rights Reserved.
//************************************************************************************************

namespace River.OneMoreAddIn.Settings
{
	using System.Runtime.InteropServices;
	using System.Threading.Tasks;
	using System.Windows.Forms;
	using Resx = Properties.Resources;


	internal partial class QuickNotesSheet : SheetBase
	{
		private const string RightArrow = "\u2192";

		private bool eventing;
		private string notebookID;
		private string sectionID;


		public QuickNotesSheet(SettingsProvider provider) : base(provider)
		{
			InitializeComponent();

			Name = nameof(QuickNotesSheet);
			Title = Resx.QuickNotesSheet_Title;

			if (NeedsLocalizing())
			{
				Localize(new string[]
				{
					"introBox",
					"notebookGroup=word_Notebook",
					"notebookButton",
					"notebookLink",
					"groupingLabel",
					"groupingBox",
					"sectionGroup=word_Section",
					"sectionButton",
					"sectionLink",
					"optionsGroup=word_Options",
					"titleBox",
					"stampBox"
				});
			}

			var settings = provider.GetCollection(Name);
			var organization = settings.Get("organization", "notebook");
			if (organization == "notebook")
			{
				notebookButton.Checked = true;
				sectionButton.Checked = false;
			}
			else
			{
				sectionButton.Checked = true;
				notebookButton.Checked = false;
			}

			notebookID = settings.Get<string>("notebookID");

			groupingBox.SelectedIndex = settings.Get("grouping", 0);

			sectionID = settings.Get<string>("sectionID");

			titleBox.Checked = settings.Get("titled", false);
			stampBox.Checked = settings.Get("stamped", false);

			eventing = true;
			ChangeOrgOption(notebookButton, null);
		}


		protected override async void OnLoad(System.EventArgs e)
		{
			base.OnLoad(e);

			// resolving the names calls into OneNote, which can block if OneNote is hung, so do it
			// on a worker thread rather than in the constructor on the UI thread
			await LoadLinkName(notebookLink, notebookID);
			await LoadLinkName(sectionLink, sectionID);
		}


		private async Task LoadLinkName(LinkLabel link, string nodeID)
		{
			if (string.IsNullOrWhiteSpace(nodeID))
			{
				return;
			}

			try
			{
				var name = await Task.Run(() => ReadLinkName(link == notebookLink, nodeID));
				if (name is not null && !IsDisposed)
				{
					link.Text = name;
				}
			}
			catch (System.Exception exc)
			{
				logger.WriteLine("could not read the quicknotes target", exc);
			}
		}


		private async Task SetLinkName(LinkLabel link, string nodeID)
		{
			var name = await ReadLinkName(link == notebookLink, nodeID);
			if (name is not null)
			{
				link.Text = name;
			}
		}


		// gets the display name of the notebook or section, or null if it cannot be found
		private async Task<string> ReadLinkName(bool isNotebook, string nodeID)
		{
			await using var one = new OneNote();

			try
			{
				if (isNotebook)
				{
					var node = one.GetHierarchyNode(nodeID);
					if (node != null)
					{
						return node.Name;
					}
				}
				else
				{
					var info = await one.GetSectionInfo(nodeID);
					if (info != null)
					{
						return info.Path.Substring(1).Replace("/", $" {RightArrow} ");
					}
				}
			}
			catch (COMException exc) when ((uint)exc.ErrorCode == ErrorCodes.hrObjectMissing)
			{
				logger.WriteLine("could not find expected quicknotes target");
			}

			return null;
		}


		private void ChangeOrgOption(object sender, System.EventArgs e)
		{
			if (eventing)
			{
				eventing = false;
				if (sender == notebookButton && notebookButton.Checked)
				{
					notebookLink.Enabled = true;
					groupingBox.Enabled = true;
					sectionButton.Checked = false;
					sectionLink.Enabled = false;
				}
				else if (sectionButton.Checked)
				{
					sectionLink.Enabled = true;
					notebookButton.Checked = false;
					notebookLink.Enabled = false;
					groupingBox.Enabled = false;
				}
				eventing = true;
			}
		}


		private async void SelectNotebook(object sender, System.EventArgs e)
		{
			await SingleThreaded.Invoke(async () =>
			{
				await using var one = new OneNote();
				one.SelectLocation(
					Resx.QuickNotesSheet_SelectNotebookTitle,
					Resx.QuickNotesSheet_SelectNotebookIntro,
					OneNote.Scope.Notebooks,
					async (sourceID) =>
					{
						if (!string.IsNullOrEmpty(sourceID))
						{
							notebookID = sourceID;
							await SetLinkName(notebookLink, notebookID);
							await Task.Yield();
						}
					});
			});
		}


		private async void SelectSection(object sender, System.EventArgs e)
		{
			await SingleThreaded.Invoke(async () =>
			{
				await using var one = new OneNote();
				one.SelectLocation(
					Resx.QuickNotesSheet_SelectSectionTitle,
					Resx.QuickNotesSheet_SelectSectionIntro,
					OneNote.Scope.Sections,
					async (sourceID) =>
					{
						if (!string.IsNullOrEmpty(sourceID))
						{
							sectionID = sourceID;
							await SetLinkName(sectionLink, sectionID);
							await Task.Yield();
						}
					});
			});
		}


		public override bool CollectSettings()
		{
			var settings = provider.GetCollection(Name);

			if (notebookButton.Checked && !string.IsNullOrEmpty(notebookID))
			{
				settings.Add("organization", "notebook");
				settings.Add("notebookID", notebookID);
				settings.Add("grouping", groupingBox.SelectedIndex);
				settings.Remove("sectionID");
			}
			else if (!string.IsNullOrEmpty(sectionID))
			{
				settings.Add("organization", "section");
				settings.Add("sectionID", sectionID);
				settings.Remove("notebookID");
				settings.Remove("grouping");
			}

			if (titleBox.Checked)
				settings.Add("titled", "True");
			else
				settings.Remove("titled");

			if (stampBox.Checked)
				settings.Add("stamped", "True");
			else
				settings.Remove("stamped");

			provider.SetCollection(settings);

			// restart not required
			return false;
		}
	}
}
