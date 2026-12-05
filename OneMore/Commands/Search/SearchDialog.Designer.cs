namespace River.OneMoreAddIn.Commands
{
	partial class SearchDialog
	{
		/// <summary>
		/// Required designer variable.
		/// </summary>
		private System.ComponentModel.IContainer components = null;

		/// <summary>
		/// Clean up any resources being used.
		/// </summary>
		/// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				source?.Dispose();
				components?.Dispose();
			}
			base.Dispose(disposing);
		}

		#region Windows Form Designer generated code

		/// <summary>
		/// Required method for Designer support - do not modify
		/// the contents of this method with the code editor.
		/// </summary>
		private void InitializeComponent()
		{
			this.components = new System.ComponentModel.Container();
			System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(SearchDialog));
			this.tooltip = new System.Windows.Forms.ToolTip(this.components);
			this.introLabel = new River.OneMoreAddIn.UI.MoreLabel();
			this.cancelButton = new River.OneMoreAddIn.UI.MoreButton();
			this.indexButton = new River.OneMoreAddIn.UI.MoreButton();
			this.moveButton = new River.OneMoreAddIn.UI.MoreButton();
			this.copyButton = new River.OneMoreAddIn.UI.MoreButton();
			this.findLabel = new River.OneMoreAddIn.UI.MoreLabel();
			this.findBox = new River.OneMoreAddIn.UI.MoreComboBox();
			this.searchButton = new River.OneMoreAddIn.UI.MoreButton();
			this.resultsView = new River.OneMoreAddIn.Commands.SearchResultsCardView();
			this.morePanel1 = new River.OneMoreAddIn.UI.MorePanel();
			this.prevButton = new River.OneMoreAddIn.UI.MoreButton();
			this.nextButton = new River.OneMoreAddIn.UI.MoreButton();
			this.backButton = new River.OneMoreAddIn.UI.MoreButton();
			this.forwardButton = new River.OneMoreAddIn.UI.MoreButton();
			this.homeButton = new River.OneMoreAddIn.UI.MoreButton();
			this.pageLabel = new River.OneMoreAddIn.UI.MoreLabel();
			this.progressBar = new System.Windows.Forms.ProgressBar();
			this.morePanel2 = new River.OneMoreAddIn.UI.MorePanel();
			this.optionsPanel = new River.OneMoreAddIn.UI.MorePanel();
			this.includeTocBox = new River.OneMoreAddIn.UI.MoreCheckBox();
			this.ocrBox = new River.OneMoreAddIn.UI.MoreCheckBox();
			this.emojiBox = new River.OneMoreAddIn.UI.MoreCheckBox();
			this.sortBox = new River.OneMoreAddIn.UI.MoreCheckBox();
			this.dateSelector = new River.OneMoreAddIn.UI.MoreComboBox();
			this.dateTimePicker = new River.OneMoreAddIn.UI.MoreDateTimePicker();
			this.regBox = new River.OneMoreAddIn.UI.MoreCheckBox();
			this.matchBox = new River.OneMoreAddIn.UI.MoreCheckBox();
			this.scopeBox = new River.OneMoreAddIn.UI.MoreComboBox();
			this.resultsHeaderPanel = new River.OneMoreAddIn.UI.MorePanel();
			this.selectAllLink = new River.OneMoreAddIn.UI.MoreLinkLabel();
			this.barLabel = new River.OneMoreAddIn.UI.MoreLabel();
			this.clearAllLink = new River.OneMoreAddIn.UI.MoreLinkLabel();
			this.morePanel1.SuspendLayout();
			this.morePanel2.SuspendLayout();
			this.optionsPanel.SuspendLayout();
			this.resultsHeaderPanel.SuspendLayout();
			this.SuspendLayout();
			// 
			// introLabel
			// 
			this.introLabel.AutoSize = true;
			this.introLabel.Location = new System.Drawing.Point(4, 3);
			this.introLabel.Margin = new System.Windows.Forms.Padding(4, 0, 4, 15);
			this.introLabel.Name = "introLabel";
			this.introLabel.Size = new System.Drawing.Size(603, 20);
			this.introLabel.TabIndex = 0;
			this.introLabel.Text = "Enter words in any order or \"exact phrases\", combined with AND, OR, NOT and pare" +
    "ntheses. Add \\\\ for this notebook or \\name for another.";
			this.introLabel.ThemedBack = null;
			this.introLabel.ThemedFore = null;
			// 
			// cancelButton
			// 
			this.cancelButton.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.cancelButton.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(231)))), ((int)(((byte)(231)))), ((int)(((byte)(231)))));
			this.cancelButton.DialogResult = System.Windows.Forms.DialogResult.Cancel;
			this.cancelButton.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(0)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))));
			this.cancelButton.ImageOver = null;
			this.cancelButton.Location = new System.Drawing.Point(973, 48);
			this.cancelButton.Margin = new System.Windows.Forms.Padding(4, 5, 4, 15);
			this.cancelButton.Name = "cancelButton";
			this.cancelButton.ShowBorder = true;
			this.cancelButton.Size = new System.Drawing.Size(112, 35);
			this.cancelButton.StylizeImage = false;
			this.cancelButton.TabIndex = 10;
			this.cancelButton.Text = "Cancel";
			this.cancelButton.ThemedBack = null;
			this.cancelButton.ThemedFore = null;
			this.cancelButton.UseVisualStyleBackColor = true;
			this.cancelButton.Click += new System.EventHandler(this.Nevermind);
			// 
			// indexButton
			// 
			this.indexButton.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.indexButton.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(231)))), ((int)(((byte)(231)))), ((int)(((byte)(231)))));
			this.indexButton.Enabled = false;
			this.indexButton.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(0)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))));
			this.indexButton.ImageOver = null;
			this.indexButton.Location = new System.Drawing.Point(613, 48);
			this.indexButton.Margin = new System.Windows.Forms.Padding(4, 5, 4, 15);
			this.indexButton.Name = "indexButton";
			this.indexButton.ShowBorder = true;
			this.indexButton.Size = new System.Drawing.Size(112, 35);
			this.indexButton.StylizeImage = false;
			this.indexButton.TabIndex = 7;
			this.indexButton.Text = "Index";
			this.indexButton.ThemedBack = null;
			this.indexButton.ThemedFore = null;
			this.indexButton.UseVisualStyleBackColor = true;
			this.indexButton.Visible = false;
			this.indexButton.Click += new System.EventHandler(this.IndexPressed);
			// 
			// moveButton
			// 
			this.moveButton.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.moveButton.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(231)))), ((int)(((byte)(231)))), ((int)(((byte)(231)))));
			this.moveButton.Enabled = false;
			this.moveButton.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(0)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))));
			this.moveButton.ImageOver = null;
			this.moveButton.Location = new System.Drawing.Point(853, 48);
			this.moveButton.Margin = new System.Windows.Forms.Padding(4, 5, 4, 15);
			this.moveButton.Name = "moveButton";
			this.moveButton.ShowBorder = true;
			this.moveButton.Size = new System.Drawing.Size(112, 35);
			this.moveButton.StylizeImage = false;
			this.moveButton.TabIndex = 9;
			this.moveButton.Text = "Move";
			this.moveButton.ThemedBack = null;
			this.moveButton.ThemedFore = null;
			this.moveButton.UseVisualStyleBackColor = true;
			this.moveButton.Visible = false;
			this.moveButton.Click += new System.EventHandler(this.MovePressed);
			// 
			// copyButton
			// 
			this.copyButton.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.copyButton.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(231)))), ((int)(((byte)(231)))), ((int)(((byte)(231)))));
			this.copyButton.Enabled = false;
			this.copyButton.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(0)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))));
			this.copyButton.ImageOver = null;
			this.copyButton.Location = new System.Drawing.Point(733, 48);
			this.copyButton.Margin = new System.Windows.Forms.Padding(4, 5, 4, 15);
			this.copyButton.Name = "copyButton";
			this.copyButton.ShowBorder = true;
			this.copyButton.Size = new System.Drawing.Size(112, 35);
			this.copyButton.StylizeImage = false;
			this.copyButton.TabIndex = 8;
			this.copyButton.Text = "Copy";
			this.copyButton.ThemedBack = null;
			this.copyButton.ThemedFore = null;
			this.copyButton.UseVisualStyleBackColor = true;
			this.copyButton.Visible = false;
			this.copyButton.Click += new System.EventHandler(this.CopyPressed);
			// 
			// findLabel
			// 
			this.findLabel.AutoSize = true;
			this.findLabel.Location = new System.Drawing.Point(7, 11);
			this.findLabel.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
			this.findLabel.Name = "findLabel";
			this.findLabel.Size = new System.Drawing.Size(40, 20);
			this.findLabel.TabIndex = 0;
			this.findLabel.Text = "Find";
			this.findLabel.ThemedBack = null;
			this.findLabel.ThemedFore = null;
			// 
			// findBox
			// 
			this.findBox.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.findBox.FormattingEnabled = true;
			this.findBox.Location = new System.Drawing.Point(58, 9);
			this.findBox.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
			this.findBox.Name = "findBox";
			this.findBox.Size = new System.Drawing.Size(761, 26);
			this.findBox.TabIndex = 1;
			this.findBox.ThemedBack = null;
			this.findBox.ThemedFore = null;
			this.findBox.SelectedIndexChanged += new System.EventHandler(this.SelectedQuery);
			this.findBox.TextChanged += new System.EventHandler(this.ChangedText);
			this.findBox.KeyDown += new System.Windows.Forms.KeyEventHandler(this.SearchOnKeydown);
			// 
			// searchButton
			// 
			this.searchButton.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.searchButton.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(231)))), ((int)(((byte)(231)))), ((int)(((byte)(231)))));
			this.searchButton.Enabled = false;
			this.searchButton.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(0)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))));
			this.searchButton.Image = global::River.OneMoreAddIn.Properties.Resources.m_Search;
			this.searchButton.ImageOver = null;
			this.searchButton.Location = new System.Drawing.Point(1016, 9);
			this.searchButton.Margin = new System.Windows.Forms.Padding(4, 5, 4, 15);
			this.searchButton.Name = "searchButton";
			this.searchButton.ShowBorder = true;
			this.searchButton.Size = new System.Drawing.Size(68, 32);
			this.searchButton.StylizeImage = true;
			this.searchButton.TabIndex = 3;
			this.searchButton.ThemedBack = null;
			this.searchButton.ThemedFore = null;
			this.searchButton.UseVisualStyleBackColor = true;
			this.searchButton.Click += new System.EventHandler(this.Search);
			// 
			// resultsView
			// 
			this.resultsView.AutoScroll = true;
			this.resultsView.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(171)))), ((int)(((byte)(171)))), ((int)(((byte)(171)))));
			this.resultsView.Dock = System.Windows.Forms.DockStyle.Fill;
			this.resultsView.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(0)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))));
			this.resultsView.Location = new System.Drawing.Point(15, 237);
			this.resultsView.Name = "resultsView";
			this.resultsView.Size = new System.Drawing.Size(1092, 410);
			this.resultsView.TabIndex = 3;
			this.resultsView.TabStop = false;
			this.resultsView.KeyDown += new System.Windows.Forms.KeyEventHandler(this.HandleNavKey);
			// 
			// morePanel1
			// 
			this.morePanel1.BottomBorderColor = System.Drawing.SystemColors.ActiveBorder;
			this.morePanel1.BottomBorderSize = 0;
			this.morePanel1.Controls.Add(this.homeButton);
			this.morePanel1.Controls.Add(this.forwardButton);
			this.morePanel1.Controls.Add(this.backButton);
			this.morePanel1.Controls.Add(this.prevButton);
			this.morePanel1.Controls.Add(this.nextButton);
			this.morePanel1.Controls.Add(this.pageLabel);
			this.morePanel1.Controls.Add(this.progressBar);
			this.morePanel1.Controls.Add(this.indexButton);
			this.morePanel1.Controls.Add(this.copyButton);
			this.morePanel1.Controls.Add(this.moveButton);
			this.morePanel1.Controls.Add(this.cancelButton);
			this.morePanel1.Dock = System.Windows.Forms.DockStyle.Bottom;
			this.morePanel1.Location = new System.Drawing.Point(15, 647);
			this.morePanel1.Name = "morePanel1";
			this.morePanel1.Padding = new System.Windows.Forms.Padding(3);
			this.morePanel1.Size = new System.Drawing.Size(1092, 98);
			this.morePanel1.TabIndex = 4;
			this.morePanel1.ThemedBack = null;
			this.morePanel1.ThemedFore = null;
			this.morePanel1.TopBorderColor = System.Drawing.SystemColors.Control;
			this.morePanel1.TopBorderSize = 0;
			// 
			// prevButton
			// 
			this.prevButton.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(231)))), ((int)(((byte)(231)))), ((int)(((byte)(231)))));
			this.prevButton.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(0)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))));
			this.prevButton.Font = new System.Drawing.Font("Segoe UI Symbol", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
			this.prevButton.Location = new System.Drawing.Point(93, 50);
			this.prevButton.Margin = new System.Windows.Forms.Padding(4, 5, 4, 15);
			this.prevButton.Name = "prevButton";
			this.prevButton.ShowBorder = true;
			this.prevButton.Size = new System.Drawing.Size(60, 30);
			this.prevButton.Text = "▲";
			this.prevButton.TabIndex = 3;
			this.prevButton.ThemedBack = null;
			this.prevButton.ThemedFore = null;
			this.prevButton.UseVisualStyleBackColor = true;
			this.prevButton.Visible = false;
			this.prevButton.Click += new System.EventHandler(this.MoveToPreviousSelection);
			// 
			// nextButton
			// 
			this.nextButton.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(231)))), ((int)(((byte)(231)))), ((int)(((byte)(231)))));
			this.nextButton.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(0)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))));
			this.nextButton.Font = new System.Drawing.Font("Segoe UI Symbol", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
			this.nextButton.Location = new System.Drawing.Point(25, 50);
			this.nextButton.Margin = new System.Windows.Forms.Padding(4, 5, 4, 15);
			this.nextButton.Name = "nextButton";
			this.nextButton.ShowBorder = true;
			this.nextButton.Size = new System.Drawing.Size(60, 30);
			this.nextButton.Text = "▼";
			this.nextButton.TabIndex = 2;
			this.nextButton.ThemedBack = null;
			this.nextButton.ThemedFore = null;
			this.nextButton.UseVisualStyleBackColor = true;
			this.nextButton.Visible = false;
			this.nextButton.Click += new System.EventHandler(this.MoveToNextSelection);
			// 
			// backButton
			// 
			this.backButton.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(231)))), ((int)(((byte)(231)))), ((int)(((byte)(231)))));
			this.backButton.Font = new System.Drawing.Font("Segoe UI Symbol", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
			this.backButton.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(0)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))));
			this.backButton.ImageOver = null;
			this.backButton.Location = new System.Drawing.Point(181, 50);
			this.backButton.Margin = new System.Windows.Forms.Padding(4, 5, 4, 15);
			this.backButton.Name = "backButton";
			this.backButton.ShowBorder = true;
			this.backButton.Size = new System.Drawing.Size(60, 30);
			this.backButton.TabIndex = 4;
			this.backButton.Text = "←";
			this.backButton.ThemedBack = null;
			this.backButton.ThemedFore = null;
			this.backButton.UseVisualStyleBackColor = true;
			this.backButton.Visible = false;
			this.backButton.Click += new System.EventHandler(this.GoBack);
			// 
			// forwardButton
			// 
			this.forwardButton.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(231)))), ((int)(((byte)(231)))), ((int)(((byte)(231)))));
			this.forwardButton.Font = new System.Drawing.Font("Segoe UI Symbol", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
			this.forwardButton.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(0)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))));
			this.forwardButton.ImageOver = null;
			this.forwardButton.Location = new System.Drawing.Point(249, 50);
			this.forwardButton.Margin = new System.Windows.Forms.Padding(4, 5, 4, 15);
			this.forwardButton.Name = "forwardButton";
			this.forwardButton.ShowBorder = true;
			this.forwardButton.Size = new System.Drawing.Size(60, 30);
			this.forwardButton.TabIndex = 5;
			this.forwardButton.Text = "→";
			this.forwardButton.ThemedBack = null;
			this.forwardButton.ThemedFore = null;
			this.forwardButton.UseVisualStyleBackColor = true;
			this.forwardButton.Visible = false;
			this.forwardButton.Click += new System.EventHandler(this.GoForward);
			// 
			// homeButton
			// 
			this.homeButton.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(231)))), ((int)(((byte)(231)))), ((int)(((byte)(231)))));
			this.homeButton.Font = new System.Drawing.Font("Segoe UI Symbol", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
			this.homeButton.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(0)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))));
			this.homeButton.ImageOver = null;
			this.homeButton.Location = new System.Drawing.Point(317, 50);
			this.homeButton.Margin = new System.Windows.Forms.Padding(4, 5, 4, 15);
			this.homeButton.Name = "homeButton";
			this.homeButton.ShowBorder = true;
			this.homeButton.Size = new System.Drawing.Size(60, 30);
			this.homeButton.TabIndex = 6;
			this.homeButton.Text = "⌂";
			this.homeButton.ThemedBack = null;
			this.homeButton.ThemedFore = null;
			this.homeButton.UseVisualStyleBackColor = true;
			this.homeButton.Visible = false;
			this.homeButton.Click += new System.EventHandler(this.GoHome);
			// 
			// pageLabel
			// 
			this.pageLabel.AutoSize = true;
			this.pageLabel.Location = new System.Drawing.Point(21, 6);
			this.pageLabel.Margin = new System.Windows.Forms.Padding(4, 0, 4, 15);
			this.pageLabel.Name = "pageLabel";
			this.pageLabel.Size = new System.Drawing.Size(45, 20);
			this.pageLabel.TabIndex = 0;
			this.pageLabel.Text = "page";
			this.pageLabel.ThemedBack = null;
			this.pageLabel.ThemedFore = null;
			// 
			// progressBar
			// 
			this.progressBar.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.progressBar.Location = new System.Drawing.Point(25, 30);
			this.progressBar.Name = "progressBar";
			this.progressBar.Size = new System.Drawing.Size(925, 16);
			this.progressBar.Step = 1;
			this.progressBar.TabIndex = 1;
			this.progressBar.Visible = false;
			// 
			// morePanel2
			// 
			this.morePanel2.BottomBorderColor = System.Drawing.SystemColors.ActiveBorder;
			this.morePanel2.BottomBorderSize = 0;
			this.morePanel2.Controls.Add(this.introLabel);
			this.morePanel2.Dock = System.Windows.Forms.DockStyle.Top;
			this.morePanel2.Location = new System.Drawing.Point(15, 15);
			this.morePanel2.Margin = new System.Windows.Forms.Padding(0);
			this.morePanel2.Name = "morePanel2";
			this.morePanel2.Padding = new System.Windows.Forms.Padding(3);
			this.morePanel2.Size = new System.Drawing.Size(1092, 46);
			this.morePanel2.TabIndex = 0;
			this.morePanel2.ThemedBack = null;
			this.morePanel2.ThemedFore = null;
			this.morePanel2.TopBorderColor = System.Drawing.SystemColors.Control;
			this.morePanel2.TopBorderSize = 0;
			// 
			// optionsPanel
			// 
			this.optionsPanel.BottomBorderColor = System.Drawing.SystemColors.ActiveBorder;
			this.optionsPanel.BottomBorderSize = 0;
			this.optionsPanel.Controls.Add(this.sortBox);
			this.optionsPanel.Controls.Add(this.emojiBox);
			this.optionsPanel.Controls.Add(this.ocrBox);
			this.optionsPanel.Controls.Add(this.includeTocBox);
			this.optionsPanel.Controls.Add(this.dateSelector);
			this.optionsPanel.Controls.Add(this.dateTimePicker);
			this.optionsPanel.Controls.Add(this.regBox);
			this.optionsPanel.Controls.Add(this.matchBox);
			this.optionsPanel.Controls.Add(this.scopeBox);
			this.optionsPanel.Controls.Add(this.findBox);
			this.optionsPanel.Controls.Add(this.findLabel);
			this.optionsPanel.Controls.Add(this.searchButton);
			this.optionsPanel.Dock = System.Windows.Forms.DockStyle.Top;
			this.optionsPanel.Location = new System.Drawing.Point(15, 61);
			this.optionsPanel.Margin = new System.Windows.Forms.Padding(0);
			this.optionsPanel.Name = "optionsPanel";
			this.optionsPanel.Padding = new System.Windows.Forms.Padding(3);
			this.optionsPanel.Size = new System.Drawing.Size(1092, 86);
			this.optionsPanel.TabIndex = 1;
			this.optionsPanel.ThemedBack = null;
			this.optionsPanel.ThemedFore = null;
			this.optionsPanel.TopBorderColor = System.Drawing.SystemColors.Control;
			this.optionsPanel.TopBorderSize = 0;
			//
			// sortBox
			//
			this.sortBox.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(231)))), ((int)(((byte)(231)))), ((int)(((byte)(231)))));
			this.sortBox.Appearance = System.Windows.Forms.Appearance.Button;
			this.sortBox.Cursor = System.Windows.Forms.Cursors.Hand;
			this.sortBox.Font = new System.Drawing.Font("Segoe UI Symbol", 11F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
			this.sortBox.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(0)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))));
			this.sortBox.Location = new System.Drawing.Point(262, 44);
			this.sortBox.Margin = new System.Windows.Forms.Padding(4, 5, 4, 3);
			this.sortBox.Name = "sortBox";
			this.sortBox.Size = new System.Drawing.Size(32, 32);
			this.sortBox.StylizeImage = false;
			this.sortBox.TabIndex = 9;
			this.sortBox.Text = "\U0001F551";
			this.sortBox.ThemedBack = null;
			this.sortBox.ThemedFore = null;
			this.sortBox.UseVisualStyleBackColor = false;
			this.sortBox.CheckedChanged += new System.EventHandler(this.ToggleSortBox);
			//
			// includeTocBox
			//
			this.includeTocBox.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(231)))), ((int)(((byte)(231)))), ((int)(((byte)(231)))));
			this.includeTocBox.Appearance = System.Windows.Forms.Appearance.Button;
			this.includeTocBox.Cursor = System.Windows.Forms.Cursors.Hand;
			this.includeTocBox.Font = new System.Drawing.Font("Segoe UI Symbol", 11F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
			this.includeTocBox.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(0)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))));
			this.includeTocBox.Location = new System.Drawing.Point(130, 44);
			this.includeTocBox.Margin = new System.Windows.Forms.Padding(4, 5, 4, 3);
			this.includeTocBox.Name = "includeTocBox";
			this.includeTocBox.Size = new System.Drawing.Size(32, 32);
			this.includeTocBox.StylizeImage = false;
			this.includeTocBox.TabIndex = 6;
			this.includeTocBox.Text = "☰";
			this.includeTocBox.ThemedBack = null;
			this.includeTocBox.ThemedFore = null;
			this.includeTocBox.UseVisualStyleBackColor = false;
			//
			// ocrBox
			//
			this.ocrBox.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(231)))), ((int)(((byte)(231)))), ((int)(((byte)(231)))));
			this.ocrBox.Appearance = System.Windows.Forms.Appearance.Button;
			this.ocrBox.Cursor = System.Windows.Forms.Cursors.Hand;
			this.ocrBox.Font = new System.Drawing.Font("Segoe UI Symbol", 11F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
			this.ocrBox.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(0)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))));
			this.ocrBox.Location = new System.Drawing.Point(166, 44);
			this.ocrBox.Margin = new System.Windows.Forms.Padding(4, 5, 4, 3);
			this.ocrBox.Name = "ocrBox";
			this.ocrBox.Size = new System.Drawing.Size(32, 32);
			this.ocrBox.StylizeImage = false;
			this.ocrBox.TabIndex = 7;
			this.ocrBox.Text = "\U0001F5BC";
			this.ocrBox.ThemedBack = null;
			this.ocrBox.ThemedFore = null;
			this.ocrBox.UseVisualStyleBackColor = false;
			//
			// emojiBox
			//
			this.emojiBox.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(231)))), ((int)(((byte)(231)))), ((int)(((byte)(231)))));
			this.emojiBox.Appearance = System.Windows.Forms.Appearance.Button;
			this.emojiBox.Cursor = System.Windows.Forms.Cursors.Hand;
			this.emojiBox.Font = new System.Drawing.Font("Segoe UI Symbol", 11F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
			this.emojiBox.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(0)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))));
			this.emojiBox.Location = new System.Drawing.Point(214, 44);
			this.emojiBox.Margin = new System.Windows.Forms.Padding(4, 5, 4, 3);
			this.emojiBox.Name = "emojiBox";
			this.emojiBox.Size = new System.Drawing.Size(32, 32);
			this.emojiBox.StylizeImage = false;
			this.emojiBox.TabIndex = 8;
			this.emojiBox.Text = "\U0001F642";
			this.emojiBox.ThemedBack = null;
			this.emojiBox.ThemedFore = null;
			this.emojiBox.UseVisualStyleBackColor = false;
			this.emojiBox.CheckedChanged += new System.EventHandler(this.ToggleEmojiBox);
			//
			// dateSelector
			// 
			this.dateSelector.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.dateSelector.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
			this.dateSelector.Enabled = false;
			this.dateSelector.FormattingEnabled = true;
			this.dateSelector.Items.AddRange(new object[] {
            "Any date",
            "Created after",
            "Created before",
            "Modified after",
            "Modified before"});
			this.dateSelector.Location = new System.Drawing.Point(585, 44);
			this.dateSelector.Name = "dateSelector";
			this.dateSelector.Size = new System.Drawing.Size(234, 27);
			this.dateSelector.TabIndex = 10;
			this.dateSelector.ThemedBack = null;
			this.dateSelector.ThemedFore = null;
			this.dateSelector.SelectedIndexChanged += new System.EventHandler(this.ChangeDateSelector);
			// 
			// dateTimePicker
			// 
			this.dateTimePicker.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.dateTimePicker.Enabled = false;
			this.dateTimePicker.Format = System.Windows.Forms.DateTimePickerFormat.Short;
			this.dateTimePicker.Location = new System.Drawing.Point(826, 44);
			this.dateTimePicker.MaxDate = new System.DateTime(3000, 12, 31, 0, 0, 0, 0);
			this.dateTimePicker.MinDate = new System.DateTime(1990, 1, 1, 0, 0, 0, 0);
			this.dateTimePicker.Name = "dateTimePicker";
			this.dateTimePicker.Size = new System.Drawing.Size(183, 26);
			this.dateTimePicker.TabIndex = 11;
			// 
			// regBox
			// 
			this.regBox.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(231)))), ((int)(((byte)(231)))), ((int)(((byte)(231)))));
			this.regBox.Appearance = System.Windows.Forms.Appearance.Button;
			this.regBox.Cursor = System.Windows.Forms.Cursors.Hand;
			this.regBox.Font = new System.Drawing.Font("Consolas", 11F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
			this.regBox.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(0)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))));
			this.regBox.Location = new System.Drawing.Point(94, 44);
			this.regBox.Margin = new System.Windows.Forms.Padding(4, 5, 4, 3);
			this.regBox.Name = "regBox";
			this.regBox.Size = new System.Drawing.Size(32, 32);
			this.regBox.StylizeImage = false;
			this.regBox.TabIndex = 5;
			this.regBox.Text = ".*";
			this.regBox.ThemedBack = null;
			this.regBox.ThemedFore = null;
			this.regBox.UseVisualStyleBackColor = false;
			this.regBox.CheckedChanged += new System.EventHandler(this.TogglerRegBox);
			// 
			// matchBox
			// 
			this.matchBox.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(231)))), ((int)(((byte)(231)))), ((int)(((byte)(231)))));
			this.matchBox.Appearance = System.Windows.Forms.Appearance.Button;
			this.matchBox.Cursor = System.Windows.Forms.Cursors.Hand;
			this.matchBox.Font = new System.Drawing.Font("Segoe UI Semibold", 10F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
			this.matchBox.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(0)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))));
			this.matchBox.Location = new System.Drawing.Point(58, 44);
			this.matchBox.Margin = new System.Windows.Forms.Padding(4, 5, 4, 3);
			this.matchBox.Name = "matchBox";
			this.matchBox.Size = new System.Drawing.Size(32, 32);
			this.matchBox.StylizeImage = false;
			this.matchBox.TabIndex = 4;
			this.matchBox.Text = "Aa";
			this.matchBox.ThemedBack = null;
			this.matchBox.ThemedFore = null;
			this.matchBox.UseVisualStyleBackColor = false;
			// 
			// scopeBox
			// 
			this.scopeBox.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.scopeBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
			this.scopeBox.FormattingEnabled = true;
			this.scopeBox.Items.AddRange(new object[] {
            "In this notebook",
            "In this section group",
            "In this section",
            "In this page group",
            "On this page"});
			this.scopeBox.Location = new System.Drawing.Point(826, 9);
			this.scopeBox.Name = "scopeBox";
			this.scopeBox.Size = new System.Drawing.Size(183, 27);
			this.scopeBox.TabIndex = 2;
			this.scopeBox.ThemedBack = null;
			this.scopeBox.ThemedFore = null;
			this.scopeBox.SelectedIndexChanged += new System.EventHandler(this.ChangeScope);
			// 
			// resultsHeaderPanel
			// 
			this.resultsHeaderPanel.BottomBorderColor = System.Drawing.SystemColors.ActiveBorder;
			this.resultsHeaderPanel.BottomBorderSize = 0;
			this.resultsHeaderPanel.Controls.Add(this.selectAllLink);
			this.resultsHeaderPanel.Controls.Add(this.barLabel);
			this.resultsHeaderPanel.Controls.Add(this.clearAllLink);
			this.resultsHeaderPanel.Dock = System.Windows.Forms.DockStyle.Top;
			this.resultsHeaderPanel.Location = new System.Drawing.Point(15, 207);
			this.resultsHeaderPanel.Margin = new System.Windows.Forms.Padding(0);
			this.resultsHeaderPanel.Name = "resultsHeaderPanel";
			this.resultsHeaderPanel.Padding = new System.Windows.Forms.Padding(3);
			this.resultsHeaderPanel.Size = new System.Drawing.Size(1092, 30);
			this.resultsHeaderPanel.TabIndex = 2;
			this.resultsHeaderPanel.ThemedBack = null;
			this.resultsHeaderPanel.ThemedFore = null;
			this.resultsHeaderPanel.TopBorderColor = System.Drawing.SystemColors.Control;
			this.resultsHeaderPanel.TopBorderSize = 0;
			this.resultsHeaderPanel.Visible = false;
			// 
			// selectAllLink
			// 
			this.selectAllLink.ActiveLinkColor = System.Drawing.Color.Orchid;
			this.selectAllLink.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.selectAllLink.AutoSize = true;
			this.selectAllLink.Cursor = System.Windows.Forms.Cursors.Hand;
			this.selectAllLink.HoverColor = System.Drawing.Color.MediumOrchid;
			this.selectAllLink.LinkColor = System.Drawing.Color.MediumOrchid;
			this.selectAllLink.Location = new System.Drawing.Point(877, 7);
			this.selectAllLink.Name = "selectAllLink";
			this.selectAllLink.Selected = false;
			this.selectAllLink.Size = new System.Drawing.Size(73, 20);
			this.selectAllLink.StrictColors = false;
			this.selectAllLink.TabIndex = 0;
			this.selectAllLink.TabStop = true;
			this.selectAllLink.Text = "Select all";
			this.selectAllLink.ThemedBack = null;
			this.selectAllLink.ThemedFore = null;
			this.selectAllLink.VisitedLinkColor = System.Drawing.Color.MediumOrchid;
			this.selectAllLink.LinkClicked += new System.Windows.Forms.LinkLabelLinkClickedEventHandler(this.SelectAll);
			// 
			// barLabel
			// 
			this.barLabel.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.barLabel.AutoSize = true;
			this.barLabel.Location = new System.Drawing.Point(958, 7);
			this.barLabel.Name = "barLabel";
			this.barLabel.Size = new System.Drawing.Size(14, 20);
			this.barLabel.TabIndex = 1;
			this.barLabel.Text = "|";
			this.barLabel.ThemedBack = null;
			this.barLabel.ThemedFore = null;
			// 
			// clearAllLink
			// 
			this.clearAllLink.ActiveLinkColor = System.Drawing.Color.Orchid;
			this.clearAllLink.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.clearAllLink.AutoSize = true;
			this.clearAllLink.Cursor = System.Windows.Forms.Cursors.Hand;
			this.clearAllLink.HoverColor = System.Drawing.Color.MediumOrchid;
			this.clearAllLink.LinkColor = System.Drawing.Color.MediumOrchid;
			this.clearAllLink.Location = new System.Drawing.Point(972, 7);
			this.clearAllLink.Name = "clearAllLink";
			this.clearAllLink.Selected = false;
			this.clearAllLink.Size = new System.Drawing.Size(113, 20);
			this.clearAllLink.StrictColors = false;
			this.clearAllLink.TabIndex = 2;
			this.clearAllLink.TabStop = true;
			this.clearAllLink.Text = "Clear selection";
			this.clearAllLink.ThemedBack = null;
			this.clearAllLink.ThemedFore = null;
			this.clearAllLink.VisitedLinkColor = System.Drawing.Color.MediumOrchid;
			this.clearAllLink.LinkClicked += new System.Windows.Forms.LinkLabelLinkClickedEventHandler(this.ClearSelection);
			// 
			// SearchDialog
			// 
			this.AutoScaleDimensions = new System.Drawing.SizeF(9F, 20F);
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
			this.BackColor = System.Drawing.SystemColors.ControlLight;
			this.ClientSize = new System.Drawing.Size(1122, 755);
			this.Controls.Add(this.resultsView);
			this.Controls.Add(this.resultsHeaderPanel);
			this.Controls.Add(this.optionsPanel);
			this.Controls.Add(this.morePanel2);
			this.Controls.Add(this.morePanel1);
			this.ForeColor = System.Drawing.SystemColors.ControlText;
			this.Icon = ((System.Drawing.Icon)(resources.GetObject("$this.Icon")));
			this.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
			this.MaximizeBox = false;
			this.MinimizeBox = false;
			this.MinimumSize = new System.Drawing.Size(800, 400);
			this.Name = "SearchDialog";
			this.Padding = new System.Windows.Forms.Padding(15, 15, 15, 10);
			this.Text = "Search";
			this.morePanel1.ResumeLayout(false);
			this.morePanel1.PerformLayout();
			this.morePanel2.ResumeLayout(false);
			this.morePanel2.PerformLayout();
			this.optionsPanel.ResumeLayout(false);
			this.optionsPanel.PerformLayout();
			this.resultsHeaderPanel.ResumeLayout(false);
			this.resultsHeaderPanel.PerformLayout();
			this.ResumeLayout(false);

		}

		#endregion

		private UI.MoreLabel introLabel;
		private UI.MoreButton cancelButton;
		private UI.MoreButton indexButton;
		private UI.MoreButton moveButton;
		private UI.MoreButton copyButton;
		private UI.MoreLabel findLabel;
		private UI.MoreComboBox findBox;
		private UI.MoreButton searchButton;
		private SearchResultsCardView resultsView;
		private UI.MorePanel morePanel1;
		private UI.MorePanel morePanel2;
		private UI.MorePanel optionsPanel;
		private UI.MorePanel resultsHeaderPanel;
		private UI.MoreLinkLabel selectAllLink;
		private UI.MoreLabel barLabel;
		private UI.MoreLinkLabel clearAllLink;
		private System.Windows.Forms.ProgressBar progressBar;
		private UI.MoreLabel pageLabel;
		private UI.MoreComboBox scopeBox;
		private UI.MoreCheckBox regBox;
		private UI.MoreCheckBox matchBox;
		private UI.MoreButton prevButton;
		private UI.MoreButton nextButton;
		private UI.MoreButton backButton;
		private UI.MoreButton forwardButton;
		private UI.MoreButton homeButton;
		private UI.MoreComboBox dateSelector;
		private River.OneMoreAddIn.UI.MoreDateTimePicker dateTimePicker;
		private UI.MoreCheckBox includeTocBox;
		private UI.MoreCheckBox ocrBox;
		private UI.MoreCheckBox emojiBox;
		private UI.MoreCheckBox sortBox;
		private System.Windows.Forms.ToolTip tooltip;
	}
}
