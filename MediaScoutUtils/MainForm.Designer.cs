namespace MediaScoutUtils
{
   partial class MainForm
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
         if (disposing && (components != null))
         {
            components.Dispose();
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
         this.tabControlMain = new System.Windows.Forms.TabControl();

         this.tabMovieStub = new System.Windows.Forms.TabPage();
         this.lblMovieRootFolder = new System.Windows.Forms.Label();
         this.txtMovieRootFolder = new System.Windows.Forms.TextBox();
         this.btnMovieBrowseRootFolder = new System.Windows.Forms.Button();
         this.lblMovieTitle = new System.Windows.Forms.Label();
         this.txtMovieTitle = new System.Windows.Forms.TextBox();
         this.lblMovieYear = new System.Windows.Forms.Label();
         this.txtMovieYear = new System.Windows.Forms.TextBox();
         this.lblMovieExtension = new System.Windows.Forms.Label();
         this.cboMovieExtension = new System.Windows.Forms.ComboBox();
         this.btnQueryMovie = new System.Windows.Forms.Button();
         this.lblMovieCount = new System.Windows.Forms.Label();
         this.numMovieCount = new System.Windows.Forms.NumericUpDown();
         this.chkMovieUseDummyFilename = new System.Windows.Forms.CheckBox();
         this.txtMovieDummyFilename = new System.Windows.Forms.TextBox();
         this.chkMovieIncludeMetadata = new System.Windows.Forms.CheckBox();
         this.chkMovieUnsorted = new System.Windows.Forms.CheckBox();
         this.btnCreateMovieStub = new System.Windows.Forms.Button();
         this.btnDeleteMovieStub = new System.Windows.Forms.Button();
         this.txtMovieLog = new System.Windows.Forms.TextBox();

         this.tabTVShowStub = new System.Windows.Forms.TabPage();
         this.lblTVRootFolder = new System.Windows.Forms.Label();
         this.txtTVRootFolder = new System.Windows.Forms.TextBox();
         this.btnTVBrowseRootFolder = new System.Windows.Forms.Button();
         this.lblShowName = new System.Windows.Forms.Label();
         this.txtShowName = new System.Windows.Forms.TextBox();
         this.lblTVExtension = new System.Windows.Forms.Label();
         this.cboTVExtension = new System.Windows.Forms.ComboBox();
         this.chkTVIncludeMetadata = new System.Windows.Forms.CheckBox();
         this.btnQueryTVShow = new System.Windows.Forms.Button();
         this.lblTVCount = new System.Windows.Forms.Label();
         this.numTVCount = new System.Windows.Forms.NumericUpDown();
         this.dgvSeasons = new System.Windows.Forms.DataGridView();
         this.btnAddSeasonRow = new System.Windows.Forms.Button();
         this.btnRemoveSeasonRow = new System.Windows.Forms.Button();
         this.lblQuickFill = new System.Windows.Forms.Label();
         this.lblQuickFillSeasons = new System.Windows.Forms.Label();
         this.numQuickFillSeasons = new System.Windows.Forms.NumericUpDown();
         this.lblQuickFillEpisodes = new System.Windows.Forms.Label();
         this.numQuickFillEpisodes = new System.Windows.Forms.NumericUpDown();
         this.btnQuickFillAppend = new System.Windows.Forms.Button();
         this.chkTVUseDummyFilename = new System.Windows.Forms.CheckBox();
         this.txtTVDummyFilename = new System.Windows.Forms.TextBox();
         this.chkTVUnsorted = new System.Windows.Forms.CheckBox();
         this.progressBarTV = new System.Windows.Forms.ProgressBar();
         this.txtTVLog = new System.Windows.Forms.TextBox();
         this.btnCreateTVStub = new System.Windows.Forms.Button();
         this.btnDeleteTVStub = new System.Windows.Forms.Button();

         this.tabControlMain.SuspendLayout();
         this.tabMovieStub.SuspendLayout();
         this.tabTVShowStub.SuspendLayout();
         ((System.ComponentModel.ISupportInitialize)(this.numMovieCount)).BeginInit();
         ((System.ComponentModel.ISupportInitialize)(this.numTVCount)).BeginInit();
         ((System.ComponentModel.ISupportInitialize)(this.dgvSeasons)).BeginInit();
         ((System.ComponentModel.ISupportInitialize)(this.numQuickFillSeasons)).BeginInit();
         ((System.ComponentModel.ISupportInitialize)(this.numQuickFillEpisodes)).BeginInit();
         this.SuspendLayout();
         //
         // tabControlMain
         //
         this.tabControlMain.Controls.Add(this.tabMovieStub);
         this.tabControlMain.Controls.Add(this.tabTVShowStub);
         this.tabControlMain.Dock = System.Windows.Forms.DockStyle.Fill;
         this.tabControlMain.Location = new System.Drawing.Point(0, 0);
         this.tabControlMain.Name = "tabControlMain";
         this.tabControlMain.SelectedIndex = 0;
         this.tabControlMain.Size = new System.Drawing.Size(820, 680);
         this.tabControlMain.TabIndex = 0;
         //
         // tabMovieStub
         //
         this.tabMovieStub.Controls.Add(this.lblMovieRootFolder);
         this.tabMovieStub.Controls.Add(this.txtMovieRootFolder);
         this.tabMovieStub.Controls.Add(this.btnMovieBrowseRootFolder);
         this.tabMovieStub.Controls.Add(this.lblMovieTitle);
         this.tabMovieStub.Controls.Add(this.txtMovieTitle);
         this.tabMovieStub.Controls.Add(this.lblMovieYear);
         this.tabMovieStub.Controls.Add(this.txtMovieYear);
         this.tabMovieStub.Controls.Add(this.lblMovieExtension);
         this.tabMovieStub.Controls.Add(this.cboMovieExtension);
         this.tabMovieStub.Controls.Add(this.btnQueryMovie);
         this.tabMovieStub.Controls.Add(this.lblMovieCount);
         this.tabMovieStub.Controls.Add(this.numMovieCount);
         this.tabMovieStub.Controls.Add(this.chkMovieUseDummyFilename);
         this.tabMovieStub.Controls.Add(this.txtMovieDummyFilename);
         this.tabMovieStub.Controls.Add(this.chkMovieIncludeMetadata);
         this.tabMovieStub.Controls.Add(this.chkMovieUnsorted);
         this.tabMovieStub.Controls.Add(this.btnCreateMovieStub);
         this.tabMovieStub.Controls.Add(this.btnDeleteMovieStub);
         this.tabMovieStub.Controls.Add(this.txtMovieLog);
         this.tabMovieStub.Location = new System.Drawing.Point(4, 24);
         this.tabMovieStub.Name = "tabMovieStub";
         this.tabMovieStub.Padding = new System.Windows.Forms.Padding(3);
         this.tabMovieStub.Size = new System.Drawing.Size(812, 652);
         this.tabMovieStub.TabIndex = 0;
         this.tabMovieStub.Text = "Movie Stub";
         this.tabMovieStub.UseVisualStyleBackColor = true;
         //
         // lblMovieRootFolder
         //
         this.lblMovieRootFolder.AutoSize = true;
         this.lblMovieRootFolder.Location = new System.Drawing.Point(20, 20);
         this.lblMovieRootFolder.Name = "lblMovieRootFolder";
         this.lblMovieRootFolder.Size = new System.Drawing.Size(115, 15);
         this.lblMovieRootFolder.TabIndex = 0;
         this.lblMovieRootFolder.Text = "Movies Root Folder:";
         //
         // txtMovieRootFolder
         //
         this.txtMovieRootFolder.Location = new System.Drawing.Point(170, 17);
         this.txtMovieRootFolder.Name = "txtMovieRootFolder";
         this.txtMovieRootFolder.Size = new System.Drawing.Size(500, 23);
         this.txtMovieRootFolder.TabIndex = 1;
         //
         // btnMovieBrowseRootFolder
         //
         this.btnMovieBrowseRootFolder.Location = new System.Drawing.Point(680, 16);
         this.btnMovieBrowseRootFolder.Name = "btnMovieBrowseRootFolder";
         this.btnMovieBrowseRootFolder.Size = new System.Drawing.Size(90, 25);
         this.btnMovieBrowseRootFolder.TabIndex = 2;
         this.btnMovieBrowseRootFolder.Text = "Browse...";
         this.btnMovieBrowseRootFolder.UseVisualStyleBackColor = true;
         this.btnMovieBrowseRootFolder.Click += new System.EventHandler(this.btnMovieBrowseRootFolder_Click);
         //
         // lblMovieTitle
         //
         this.lblMovieTitle.AutoSize = true;
         this.lblMovieTitle.Location = new System.Drawing.Point(20, 60);
         this.lblMovieTitle.Name = "lblMovieTitle";
         this.lblMovieTitle.Size = new System.Drawing.Size(33, 15);
         this.lblMovieTitle.TabIndex = 3;
         this.lblMovieTitle.Text = "Title:";
         //
         // txtMovieTitle
         //
         this.txtMovieTitle.Location = new System.Drawing.Point(170, 57);
         this.txtMovieTitle.Name = "txtMovieTitle";
         this.txtMovieTitle.Size = new System.Drawing.Size(300, 23);
         this.txtMovieTitle.TabIndex = 4;
         //
         // lblMovieYear
         //
         this.lblMovieYear.AutoSize = true;
         this.lblMovieYear.Location = new System.Drawing.Point(490, 60);
         this.lblMovieYear.Name = "lblMovieYear";
         this.lblMovieYear.Size = new System.Drawing.Size(36, 15);
         this.lblMovieYear.TabIndex = 5;
         this.lblMovieYear.Text = "Year:";
         //
         // txtMovieYear
         //
         this.txtMovieYear.Location = new System.Drawing.Point(545, 57);
         this.txtMovieYear.Name = "txtMovieYear";
         this.txtMovieYear.Size = new System.Drawing.Size(80, 23);
         this.txtMovieYear.TabIndex = 6;
         //
         // lblMovieExtension
         //
         this.lblMovieExtension.AutoSize = true;
         this.lblMovieExtension.Location = new System.Drawing.Point(650, 60);
         this.lblMovieExtension.Name = "lblMovieExtension";
         this.lblMovieExtension.Size = new System.Drawing.Size(63, 15);
         this.lblMovieExtension.TabIndex = 7;
         this.lblMovieExtension.Text = "Extension:";
         //
         // cboMovieExtension
         //
         this.cboMovieExtension.FormattingEnabled = true;
         this.cboMovieExtension.Location = new System.Drawing.Point(719, 57);
         this.cboMovieExtension.Name = "cboMovieExtension";
         this.cboMovieExtension.Size = new System.Drawing.Size(73, 23);
         this.cboMovieExtension.TabIndex = 8;
         //
         // btnQueryMovie
         //
         this.btnQueryMovie.Location = new System.Drawing.Point(170, 90);
         this.btnQueryMovie.Name = "btnQueryMovie";
         this.btnQueryMovie.Size = new System.Drawing.Size(180, 25);
         this.btnQueryMovie.TabIndex = 9;
         this.btnQueryMovie.Text = "Query TMDB...";
         this.btnQueryMovie.UseVisualStyleBackColor = true;
         this.btnQueryMovie.Click += new System.EventHandler(this.btnQueryMovie_Click);
         //
         // lblMovieCount
         //
         this.lblMovieCount.AutoSize = true;
         this.lblMovieCount.Location = new System.Drawing.Point(380, 97);
         this.lblMovieCount.Name = "lblMovieCount";
         this.lblMovieCount.Size = new System.Drawing.Size(45, 15);
         this.lblMovieCount.TabIndex = 9;
         this.lblMovieCount.Text = "Count:";
         //
         // numMovieCount
         //
         this.numMovieCount.Location = new System.Drawing.Point(430, 92);
         this.numMovieCount.Maximum = new decimal(new int[] { 500, 0, 0, 0 });
         this.numMovieCount.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
         this.numMovieCount.Name = "numMovieCount";
         this.numMovieCount.Size = new System.Drawing.Size(60, 23);
         this.numMovieCount.TabIndex = 10;
         this.numMovieCount.Value = new decimal(new int[] { 1, 0, 0, 0 });
         //
         // chkMovieUseDummyFilename
         //
         this.chkMovieUseDummyFilename.AutoSize = true;
         this.chkMovieUseDummyFilename.Location = new System.Drawing.Point(170, 127);
         this.chkMovieUseDummyFilename.Name = "chkMovieUseDummyFilename";
         this.chkMovieUseDummyFilename.Size = new System.Drawing.Size(133, 19);
         this.chkMovieUseDummyFilename.TabIndex = 11;
         this.chkMovieUseDummyFilename.Text = "Use dummy filename:";
         this.chkMovieUseDummyFilename.UseVisualStyleBackColor = true;
         this.chkMovieUseDummyFilename.CheckedChanged += new System.EventHandler(this.chkMovieUseDummyFilename_CheckedChanged);
         //
         // txtMovieDummyFilename
         //
         this.txtMovieDummyFilename.Enabled = false;
         this.txtMovieDummyFilename.Location = new System.Drawing.Point(320, 124);
         this.txtMovieDummyFilename.Name = "txtMovieDummyFilename";
         this.txtMovieDummyFilename.Size = new System.Drawing.Size(140, 23);
         this.txtMovieDummyFilename.TabIndex = 12;
         this.txtMovieDummyFilename.Text = "foobar";
         //
         // chkMovieIncludeMetadata
         //
         this.chkMovieIncludeMetadata.AutoSize = true;
         this.chkMovieIncludeMetadata.Location = new System.Drawing.Point(170, 162);
         this.chkMovieIncludeMetadata.Name = "chkMovieIncludeMetadata";
         this.chkMovieIncludeMetadata.Size = new System.Drawing.Size(240, 19);
         this.chkMovieIncludeMetadata.TabIndex = 13;
         this.chkMovieIncludeMetadata.Text = "Include metadata (mymovies.xml)";
         this.chkMovieIncludeMetadata.UseVisualStyleBackColor = true;
         //
         // chkMovieUnsorted
         //
         this.chkMovieUnsorted.AutoSize = true;
         this.chkMovieUnsorted.Location = new System.Drawing.Point(450, 162);
         this.chkMovieUnsorted.Name = "chkMovieUnsorted";
         this.chkMovieUnsorted.Size = new System.Drawing.Size(210, 19);
         this.chkMovieUnsorted.TabIndex = 14;
         this.chkMovieUnsorted.Text = "Create as unsorted (no folder)";
         this.chkMovieUnsorted.UseVisualStyleBackColor = true;
         this.chkMovieUnsorted.CheckedChanged += new System.EventHandler(this.chkMovieUnsorted_CheckedChanged);
         //
         // btnCreateMovieStub
         //
         this.btnCreateMovieStub.Location = new System.Drawing.Point(170, 200);
         this.btnCreateMovieStub.Name = "btnCreateMovieStub";
         this.btnCreateMovieStub.Size = new System.Drawing.Size(180, 40);
         this.btnCreateMovieStub.TabIndex = 15;
         this.btnCreateMovieStub.Text = "Create Movie Stub";
         this.btnCreateMovieStub.UseVisualStyleBackColor = true;
         this.btnCreateMovieStub.Click += new System.EventHandler(this.btnCreateMovieStub_Click);
         //
         // btnDeleteMovieStub
         //
         this.btnDeleteMovieStub.Location = new System.Drawing.Point(360, 200);
         this.btnDeleteMovieStub.Name = "btnDeleteMovieStub";
         this.btnDeleteMovieStub.Size = new System.Drawing.Size(180, 40);
         this.btnDeleteMovieStub.TabIndex = 16;
         this.btnDeleteMovieStub.Text = "Delete Movie Stub";
         this.btnDeleteMovieStub.UseVisualStyleBackColor = true;
         this.btnDeleteMovieStub.Click += new System.EventHandler(this.btnDeleteMovieStub_Click);
         //
         // txtMovieLog
         //
         this.txtMovieLog.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom)
                     | System.Windows.Forms.AnchorStyles.Left)
                     | System.Windows.Forms.AnchorStyles.Right)));
         this.txtMovieLog.Location = new System.Drawing.Point(20, 255);
         this.txtMovieLog.Multiline = true;
         this.txtMovieLog.Name = "txtMovieLog";
         this.txtMovieLog.ReadOnly = true;
         this.txtMovieLog.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
         this.txtMovieLog.Size = new System.Drawing.Size(772, 370);
         this.txtMovieLog.TabIndex = 17;
         //
         // tabTVShowStub
         //
         this.tabTVShowStub.Controls.Add(this.lblTVRootFolder);
         this.tabTVShowStub.Controls.Add(this.txtTVRootFolder);
         this.tabTVShowStub.Controls.Add(this.btnTVBrowseRootFolder);
         this.tabTVShowStub.Controls.Add(this.lblShowName);
         this.tabTVShowStub.Controls.Add(this.txtShowName);
         this.tabTVShowStub.Controls.Add(this.lblTVExtension);
         this.tabTVShowStub.Controls.Add(this.cboTVExtension);
         this.tabTVShowStub.Controls.Add(this.chkTVIncludeMetadata);
         this.tabTVShowStub.Controls.Add(this.btnQueryTVShow);
         this.tabTVShowStub.Controls.Add(this.lblTVCount);
         this.tabTVShowStub.Controls.Add(this.numTVCount);
         this.tabTVShowStub.Controls.Add(this.dgvSeasons);
         this.tabTVShowStub.Controls.Add(this.btnAddSeasonRow);
         this.tabTVShowStub.Controls.Add(this.btnRemoveSeasonRow);
         this.tabTVShowStub.Controls.Add(this.lblQuickFill);
         this.tabTVShowStub.Controls.Add(this.lblQuickFillSeasons);
         this.tabTVShowStub.Controls.Add(this.numQuickFillSeasons);
         this.tabTVShowStub.Controls.Add(this.lblQuickFillEpisodes);
         this.tabTVShowStub.Controls.Add(this.numQuickFillEpisodes);
         this.tabTVShowStub.Controls.Add(this.btnQuickFillAppend);
         this.tabTVShowStub.Controls.Add(this.chkTVUseDummyFilename);
         this.tabTVShowStub.Controls.Add(this.txtTVDummyFilename);
         this.tabTVShowStub.Controls.Add(this.chkTVUnsorted);
         this.tabTVShowStub.Controls.Add(this.progressBarTV);
         this.tabTVShowStub.Controls.Add(this.txtTVLog);
         this.tabTVShowStub.Controls.Add(this.btnCreateTVStub);
         this.tabTVShowStub.Controls.Add(this.btnDeleteTVStub);
         this.tabTVShowStub.Location = new System.Drawing.Point(4, 24);
         this.tabTVShowStub.Name = "tabTVShowStub";
         this.tabTVShowStub.Padding = new System.Windows.Forms.Padding(3);
         this.tabTVShowStub.Size = new System.Drawing.Size(812, 652);
         this.tabTVShowStub.TabIndex = 1;
         this.tabTVShowStub.Text = "TV Show Stub";
         this.tabTVShowStub.UseVisualStyleBackColor = true;
         //
         // lblTVRootFolder
         //
         this.lblTVRootFolder.AutoSize = true;
         this.lblTVRootFolder.Location = new System.Drawing.Point(20, 20);
         this.lblTVRootFolder.Name = "lblTVRootFolder";
         this.lblTVRootFolder.Size = new System.Drawing.Size(133, 15);
         this.lblTVRootFolder.TabIndex = 0;
         this.lblTVRootFolder.Text = "TV Shows Root Folder:";
         //
         // txtTVRootFolder
         //
         this.txtTVRootFolder.Location = new System.Drawing.Point(180, 17);
         this.txtTVRootFolder.Name = "txtTVRootFolder";
         this.txtTVRootFolder.Size = new System.Drawing.Size(490, 23);
         this.txtTVRootFolder.TabIndex = 1;
         //
         // btnTVBrowseRootFolder
         //
         this.btnTVBrowseRootFolder.Location = new System.Drawing.Point(680, 16);
         this.btnTVBrowseRootFolder.Name = "btnTVBrowseRootFolder";
         this.btnTVBrowseRootFolder.Size = new System.Drawing.Size(90, 25);
         this.btnTVBrowseRootFolder.TabIndex = 2;
         this.btnTVBrowseRootFolder.Text = "Browse...";
         this.btnTVBrowseRootFolder.UseVisualStyleBackColor = true;
         this.btnTVBrowseRootFolder.Click += new System.EventHandler(this.btnTVBrowseRootFolder_Click);
         //
         // lblShowName
         //
         this.lblShowName.AutoSize = true;
         this.lblShowName.Location = new System.Drawing.Point(20, 60);
         this.lblShowName.Name = "lblShowName";
         this.lblShowName.Size = new System.Drawing.Size(79, 15);
         this.lblShowName.TabIndex = 3;
         this.lblShowName.Text = "Show Name:";
         //
         // txtShowName
         //
         this.txtShowName.Location = new System.Drawing.Point(180, 57);
         this.txtShowName.Name = "txtShowName";
         this.txtShowName.Size = new System.Drawing.Size(300, 23);
         this.txtShowName.TabIndex = 4;
         //
         // lblTVExtension
         //
         this.lblTVExtension.AutoSize = true;
         this.lblTVExtension.Location = new System.Drawing.Point(500, 60);
         this.lblTVExtension.Name = "lblTVExtension";
         this.lblTVExtension.Size = new System.Drawing.Size(63, 15);
         this.lblTVExtension.TabIndex = 5;
         this.lblTVExtension.Text = "Extension:";
         //
         // cboTVExtension
         //
         this.cboTVExtension.FormattingEnabled = true;
         this.cboTVExtension.Location = new System.Drawing.Point(569, 57);
         this.cboTVExtension.Name = "cboTVExtension";
         this.cboTVExtension.Size = new System.Drawing.Size(73, 23);
         this.cboTVExtension.TabIndex = 6;
         //
         // chkTVIncludeMetadata
         //
         this.chkTVIncludeMetadata.AutoSize = true;
         this.chkTVIncludeMetadata.Location = new System.Drawing.Point(660, 60);
         this.chkTVIncludeMetadata.Name = "chkTVIncludeMetadata";
         this.chkTVIncludeMetadata.Size = new System.Drawing.Size(132, 19);
         this.chkTVIncludeMetadata.TabIndex = 7;
         this.chkTVIncludeMetadata.Text = "Include metadata";
         this.chkTVIncludeMetadata.UseVisualStyleBackColor = true;
         //
         // btnQueryTVShow
         //
         this.btnQueryTVShow.Location = new System.Drawing.Point(180, 90);
         this.btnQueryTVShow.Name = "btnQueryTVShow";
         this.btnQueryTVShow.Size = new System.Drawing.Size(180, 25);
         this.btnQueryTVShow.TabIndex = 8;
         this.btnQueryTVShow.Text = "Query TVDB...";
         this.btnQueryTVShow.UseVisualStyleBackColor = true;
         this.btnQueryTVShow.Click += new System.EventHandler(this.btnQueryTVShow_Click);
         //
         // lblTVCount
         //
         this.lblTVCount.AutoSize = true;
         this.lblTVCount.Location = new System.Drawing.Point(390, 97);
         this.lblTVCount.Name = "lblTVCount";
         this.lblTVCount.Size = new System.Drawing.Size(45, 15);
         this.lblTVCount.TabIndex = 8;
         this.lblTVCount.Text = "Count:";
         //
         // numTVCount
         //
         this.numTVCount.Location = new System.Drawing.Point(440, 92);
         this.numTVCount.Maximum = new decimal(new int[] { 500, 0, 0, 0 });
         this.numTVCount.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
         this.numTVCount.Name = "numTVCount";
         this.numTVCount.Size = new System.Drawing.Size(60, 23);
         this.numTVCount.TabIndex = 9;
         this.numTVCount.Value = new decimal(new int[] { 1, 0, 0, 0 });
         //
         // dgvSeasons
         //
         this.dgvSeasons.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom)
                     | System.Windows.Forms.AnchorStyles.Left)));
         this.dgvSeasons.AllowUserToAddRows = false;
         this.dgvSeasons.AllowUserToResizeRows = false;
         this.dgvSeasons.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize;
         this.dgvSeasons.Location = new System.Drawing.Point(20, 125);
         this.dgvSeasons.Name = "dgvSeasons";
         this.dgvSeasons.RowHeadersWidth = 25;
         this.dgvSeasons.Size = new System.Drawing.Size(420, 290);
         this.dgvSeasons.TabIndex = 10;
         //
         // btnAddSeasonRow
         //
         this.btnAddSeasonRow.Location = new System.Drawing.Point(460, 125);
         this.btnAddSeasonRow.Name = "btnAddSeasonRow";
         this.btnAddSeasonRow.Size = new System.Drawing.Size(150, 30);
         this.btnAddSeasonRow.TabIndex = 11;
         this.btnAddSeasonRow.Text = "Add Row";
         this.btnAddSeasonRow.UseVisualStyleBackColor = true;
         this.btnAddSeasonRow.Click += new System.EventHandler(this.btnAddSeasonRow_Click);
         //
         // btnRemoveSeasonRow
         //
         this.btnRemoveSeasonRow.Location = new System.Drawing.Point(460, 165);
         this.btnRemoveSeasonRow.Name = "btnRemoveSeasonRow";
         this.btnRemoveSeasonRow.Size = new System.Drawing.Size(150, 30);
         this.btnRemoveSeasonRow.TabIndex = 12;
         this.btnRemoveSeasonRow.Text = "Remove Selected Row";
         this.btnRemoveSeasonRow.UseVisualStyleBackColor = true;
         this.btnRemoveSeasonRow.Click += new System.EventHandler(this.btnRemoveSeasonRow_Click);
         //
         // lblQuickFill
         //
         this.lblQuickFill.AutoSize = true;
         this.lblQuickFill.Location = new System.Drawing.Point(460, 215);
         this.lblQuickFill.Name = "lblQuickFill";
         this.lblQuickFill.Size = new System.Drawing.Size(63, 15);
         this.lblQuickFill.TabIndex = 13;
         this.lblQuickFill.Text = "Quick Fill:";
         //
         // lblQuickFillSeasons
         //
         this.lblQuickFillSeasons.AutoSize = true;
         this.lblQuickFillSeasons.Location = new System.Drawing.Point(460, 242);
         this.lblQuickFillSeasons.Name = "lblQuickFillSeasons";
         this.lblQuickFillSeasons.Size = new System.Drawing.Size(56, 15);
         this.lblQuickFillSeasons.TabIndex = 14;
         this.lblQuickFillSeasons.Text = "Seasons:";
         //
         // numQuickFillSeasons
         //
         this.numQuickFillSeasons.Location = new System.Drawing.Point(560, 240);
         this.numQuickFillSeasons.Maximum = new decimal(new int[] { 500, 0, 0, 0 });
         this.numQuickFillSeasons.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
         this.numQuickFillSeasons.Name = "numQuickFillSeasons";
         this.numQuickFillSeasons.Size = new System.Drawing.Size(60, 23);
         this.numQuickFillSeasons.TabIndex = 15;
         this.numQuickFillSeasons.Value = new decimal(new int[] { 10, 0, 0, 0 });
         //
         // lblQuickFillEpisodes
         //
         this.lblQuickFillEpisodes.AutoSize = true;
         this.lblQuickFillEpisodes.Location = new System.Drawing.Point(460, 272);
         this.lblQuickFillEpisodes.Name = "lblQuickFillEpisodes";
         this.lblQuickFillEpisodes.Size = new System.Drawing.Size(97, 15);
         this.lblQuickFillEpisodes.TabIndex = 16;
         this.lblQuickFillEpisodes.Text = "Episodes/Season:";
         //
         // numQuickFillEpisodes
         //
         this.numQuickFillEpisodes.Location = new System.Drawing.Point(560, 270);
         this.numQuickFillEpisodes.Maximum = new decimal(new int[] { 999, 0, 0, 0 });
         this.numQuickFillEpisodes.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
         this.numQuickFillEpisodes.Name = "numQuickFillEpisodes";
         this.numQuickFillEpisodes.Size = new System.Drawing.Size(60, 23);
         this.numQuickFillEpisodes.TabIndex = 17;
         this.numQuickFillEpisodes.Value = new decimal(new int[] { 20, 0, 0, 0 });
         //
         // btnQuickFillAppend
         //
         this.btnQuickFillAppend.Location = new System.Drawing.Point(460, 305);
         this.btnQuickFillAppend.Name = "btnQuickFillAppend";
         this.btnQuickFillAppend.Size = new System.Drawing.Size(150, 30);
         this.btnQuickFillAppend.TabIndex = 18;
         this.btnQuickFillAppend.Text = "Append Seasons";
         this.btnQuickFillAppend.UseVisualStyleBackColor = true;
         this.btnQuickFillAppend.Click += new System.EventHandler(this.btnQuickFillAppend_Click);
         //
         // chkTVUseDummyFilename
         //
         this.chkTVUseDummyFilename.AutoSize = true;
         this.chkTVUseDummyFilename.Location = new System.Drawing.Point(460, 338);
         this.chkTVUseDummyFilename.Name = "chkTVUseDummyFilename";
         this.chkTVUseDummyFilename.Size = new System.Drawing.Size(133, 19);
         this.chkTVUseDummyFilename.TabIndex = 19;
         this.chkTVUseDummyFilename.Text = "Use dummy filename:";
         this.chkTVUseDummyFilename.UseVisualStyleBackColor = true;
         this.chkTVUseDummyFilename.CheckedChanged += new System.EventHandler(this.chkTVUseDummyFilename_CheckedChanged);
         //
         // txtTVDummyFilename
         //
         this.txtTVDummyFilename.Enabled = false;
         this.txtTVDummyFilename.Location = new System.Drawing.Point(460, 360);
         this.txtTVDummyFilename.Name = "txtTVDummyFilename";
         this.txtTVDummyFilename.Size = new System.Drawing.Size(140, 23);
         this.txtTVDummyFilename.TabIndex = 20;
         this.txtTVDummyFilename.Text = "foobar";
         //
         // chkTVUnsorted
         //
         this.chkTVUnsorted.AutoSize = true;
         this.chkTVUnsorted.Location = new System.Drawing.Point(460, 388);
         this.chkTVUnsorted.Name = "chkTVUnsorted";
         this.chkTVUnsorted.Size = new System.Drawing.Size(210, 19);
         this.chkTVUnsorted.TabIndex = 21;
         this.chkTVUnsorted.Text = "Create as unsorted (no folder)";
         this.chkTVUnsorted.UseVisualStyleBackColor = true;
         this.chkTVUnsorted.CheckedChanged += new System.EventHandler(this.chkTVUnsorted_CheckedChanged);
         //
         // progressBarTV
         //
         this.progressBarTV.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom)
                     | System.Windows.Forms.AnchorStyles.Left)
                     | System.Windows.Forms.AnchorStyles.Right)));
         this.progressBarTV.Location = new System.Drawing.Point(20, 430);
         this.progressBarTV.Name = "progressBarTV";
         this.progressBarTV.Size = new System.Drawing.Size(772, 20);
         this.progressBarTV.TabIndex = 22;
         //
         // txtTVLog
         //
         this.txtTVLog.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom)
                     | System.Windows.Forms.AnchorStyles.Left)
                     | System.Windows.Forms.AnchorStyles.Right)));
         this.txtTVLog.Location = new System.Drawing.Point(20, 460);
         this.txtTVLog.Multiline = true;
         this.txtTVLog.Name = "txtTVLog";
         this.txtTVLog.ReadOnly = true;
         this.txtTVLog.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
         this.txtTVLog.Size = new System.Drawing.Size(772, 105);
         this.txtTVLog.TabIndex = 23;
         //
         // btnCreateTVStub
         //
         this.btnCreateTVStub.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
         this.btnCreateTVStub.Location = new System.Drawing.Point(20, 575);
         this.btnCreateTVStub.Name = "btnCreateTVStub";
         this.btnCreateTVStub.Size = new System.Drawing.Size(190, 40);
         this.btnCreateTVStub.TabIndex = 24;
         this.btnCreateTVStub.Text = "Create TV Show Stub";
         this.btnCreateTVStub.UseVisualStyleBackColor = true;
         this.btnCreateTVStub.Click += new System.EventHandler(this.btnCreateTVStub_Click);
         //
         // btnDeleteTVStub
         //
         this.btnDeleteTVStub.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
         this.btnDeleteTVStub.Location = new System.Drawing.Point(220, 575);
         this.btnDeleteTVStub.Name = "btnDeleteTVStub";
         this.btnDeleteTVStub.Size = new System.Drawing.Size(190, 40);
         this.btnDeleteTVStub.TabIndex = 25;
         this.btnDeleteTVStub.Text = "Delete TV Show Stub";
         this.btnDeleteTVStub.UseVisualStyleBackColor = true;
         this.btnDeleteTVStub.Click += new System.EventHandler(this.btnDeleteTVStub_Click);
         //
         // MainForm
         //
         this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
         this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
         this.ClientSize = new System.Drawing.Size(820, 680);
         this.Controls.Add(this.tabControlMain);
         this.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
         this.MinimumSize = new System.Drawing.Size(700, 500);
         this.Name = "MainForm";
         this.Text = "Media Scout Utils";
         this.Load += new System.EventHandler(this.MainForm_Load);
         this.tabControlMain.ResumeLayout(false);
         this.tabMovieStub.ResumeLayout(false);
         this.tabMovieStub.PerformLayout();
         this.tabTVShowStub.ResumeLayout(false);
         this.tabTVShowStub.PerformLayout();
         ((System.ComponentModel.ISupportInitialize)(this.numMovieCount)).EndInit();
         ((System.ComponentModel.ISupportInitialize)(this.numTVCount)).EndInit();
         ((System.ComponentModel.ISupportInitialize)(this.dgvSeasons)).EndInit();
         ((System.ComponentModel.ISupportInitialize)(this.numQuickFillSeasons)).EndInit();
         ((System.ComponentModel.ISupportInitialize)(this.numQuickFillEpisodes)).EndInit();
         this.ResumeLayout(false);

      }

      #endregion

      private System.Windows.Forms.TabControl tabControlMain;

      private System.Windows.Forms.TabPage tabMovieStub;
      private System.Windows.Forms.Label lblMovieRootFolder;
      private System.Windows.Forms.TextBox txtMovieRootFolder;
      private System.Windows.Forms.Button btnMovieBrowseRootFolder;
      private System.Windows.Forms.Label lblMovieTitle;
      private System.Windows.Forms.TextBox txtMovieTitle;
      private System.Windows.Forms.Label lblMovieYear;
      private System.Windows.Forms.TextBox txtMovieYear;
      private System.Windows.Forms.Label lblMovieExtension;
      private System.Windows.Forms.ComboBox cboMovieExtension;
      private System.Windows.Forms.Button btnQueryMovie;
      private System.Windows.Forms.Label lblMovieCount;
      private System.Windows.Forms.NumericUpDown numMovieCount;
      private System.Windows.Forms.CheckBox chkMovieUseDummyFilename;
      private System.Windows.Forms.TextBox txtMovieDummyFilename;
      private System.Windows.Forms.CheckBox chkMovieIncludeMetadata;
      private System.Windows.Forms.CheckBox chkMovieUnsorted;
      private System.Windows.Forms.Button btnCreateMovieStub;
      private System.Windows.Forms.Button btnDeleteMovieStub;
      private System.Windows.Forms.TextBox txtMovieLog;

      private System.Windows.Forms.TabPage tabTVShowStub;
      private System.Windows.Forms.Label lblTVRootFolder;
      private System.Windows.Forms.TextBox txtTVRootFolder;
      private System.Windows.Forms.Button btnTVBrowseRootFolder;
      private System.Windows.Forms.Label lblShowName;
      private System.Windows.Forms.TextBox txtShowName;
      private System.Windows.Forms.Label lblTVExtension;
      private System.Windows.Forms.ComboBox cboTVExtension;
      private System.Windows.Forms.CheckBox chkTVIncludeMetadata;
      private System.Windows.Forms.Button btnQueryTVShow;
      private System.Windows.Forms.Label lblTVCount;
      private System.Windows.Forms.NumericUpDown numTVCount;
      private System.Windows.Forms.DataGridView dgvSeasons;
      private System.Windows.Forms.Button btnAddSeasonRow;
      private System.Windows.Forms.Button btnRemoveSeasonRow;
      private System.Windows.Forms.Label lblQuickFill;
      private System.Windows.Forms.Label lblQuickFillSeasons;
      private System.Windows.Forms.NumericUpDown numQuickFillSeasons;
      private System.Windows.Forms.Label lblQuickFillEpisodes;
      private System.Windows.Forms.NumericUpDown numQuickFillEpisodes;
      private System.Windows.Forms.Button btnQuickFillAppend;
      private System.Windows.Forms.CheckBox chkTVUseDummyFilename;
      private System.Windows.Forms.TextBox txtTVDummyFilename;
      private System.Windows.Forms.CheckBox chkTVUnsorted;
      private System.Windows.Forms.ProgressBar progressBarTV;
      private System.Windows.Forms.TextBox txtTVLog;
      private System.Windows.Forms.Button btnCreateTVStub;
      private System.Windows.Forms.Button btnDeleteTVStub;
   }
}
