using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using MediaScoutUtils.Dialogs;
using MediaScoutUtils.MetadataQuery;
using MediaScoutUtils.StubGenerators;

namespace MediaScoutUtils
{
    public partial class MainForm : Form
    {
        // Same extension list MediaScout itself ships with (Properties.Settings.Default.AllowedFileTypes'
        // default) - shared across all three extension comboboxes rather than repeating the Items.Add
        // calls per-combobox.
        private static readonly string[] AllowedExtensions =
        {
            ".avi", ".mkv", ".mp4", ".mpg", ".mpeg", ".ogm", ".wmv", ".divx", ".dvr-ms"
        };

        private BindingList<SeasonStubRow> _seasonRows = null!;

        // Built once and reused by both "Query TMDB.../Query TVDB..." buttons - its constructor only
        // builds a ServiceProvider (fast, no network call), so the tool still opens fine with zero
        // user-secrets configured; the friendly "not configured" message only surfaces when a query is
        // actually run. See MetadataQuery/MetadataQueryService.cs.
        private readonly MetadataQueryService _metadataQueryService = new();

        public MainForm()
        {
            InitializeComponent();
        }

        private void MainForm_Load(object sender, EventArgs e)
        {
            PopulateExtensionCombo(cboMovieExtension);
            string stubRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "MediaScout");
            txtMovieRootFolder.Text = Path.Combine(stubRoot, "Movies");

            PopulateExtensionCombo(cboTVExtension);
            txtTVRootFolder.Text = Path.Combine(stubRoot, "TV Shows");

            InitializeSeasonsGrid();
        }

        private static void PopulateExtensionCombo(ComboBox combo)
        {
            combo.Items.Clear();
            foreach (string extension in AllowedExtensions)
            {
                combo.Items.Add(extension);
            }
            combo.SelectedIndex = 0;
        }

        #region Movie Stub

        private void btnMovieBrowseRootFolder_Click(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dialog = new()
            { Description = "Select Movies root folder", UseDescriptionForTitle = true })
            {
                if (Directory.Exists(txtMovieRootFolder.Text))
                {
                    dialog.SelectedPath = txtMovieRootFolder.Text;
                }

                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    txtMovieRootFolder.Text = dialog.SelectedPath;
                }
            }
        }

        private async void btnQueryMovie_Click(object sender, EventArgs e)
        {
            string title = txtMovieTitle.Text.Trim();
            if (string.IsNullOrEmpty(title))
            {
                MessageBox.Show(this, "Enter a movie title first.", "Media Scout Utils", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            int? year = int.TryParse(txtMovieYear.Text.Trim(), out int parsedYear) ? parsedYear : null;

            btnQueryMovie.Enabled = false;
            Cursor = Cursors.WaitCursor;
            try
            {
                IReadOnlyList<MovieSearchMatch> matches = await _metadataQueryService.SearchMoviesAsync(title, year);
                List<(string Display, object Tag)> items = matches
                    .Select(match => ($"{match.Title} ({match.Year})", (object)match))
                    .ToList();

                if (SearchResultsDialog.Show(this, "Select Movie", items) is MovieSearchMatch selected)
                {
                    txtMovieTitle.Text = selected.Title;
                    txtMovieYear.Text = selected.Year;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "TMDB Query Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
                btnQueryMovie.Enabled = true;
            }
        }

        private void chkMovieUseDummyFilename_CheckedChanged(object sender, EventArgs e)
        {
            txtMovieDummyFilename.Enabled = chkMovieUseDummyFilename.Checked;
        }

        private void chkMovieUnsorted_CheckedChanged(object sender, EventArgs e)
        {
            // Metadata is a fixed "mymovies.xml" filename - multiple unsorted movies dropped straight
            // into the same root folder would stomp on each other's sidecar, so it's forced off here.
            chkMovieIncludeMetadata.Enabled = !chkMovieUnsorted.Checked;
            if (chkMovieUnsorted.Checked)
            {
                chkMovieIncludeMetadata.Checked = false;
            }
        }

        private async void btnCreateMovieStub_Click(object sender, EventArgs e)
        {
            string rootFolder = txtMovieRootFolder.Text;
            string title = txtMovieTitle.Text.Trim();
            string year = txtMovieYear.Text.Trim();
            string extension = cboMovieExtension.Text;
            bool includeMetadata = chkMovieIncludeMetadata.Checked;
            string? dummyFilename = chkMovieUseDummyFilename.Checked ? txtMovieDummyFilename.Text.Trim() : null;
            bool unsorted = chkMovieUnsorted.Checked;
            int count = (int)numMovieCount.Value;

            if (string.IsNullOrEmpty(title))
            {
                MessageBox.Show(this, "Enter a movie title first.", "Media Scout Utils", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            IProgress<string> progress = new Progress<string>(message => txtMovieLog.AppendText(message + Environment.NewLine));

            SetMovieControlsEnabled(false);
            Cursor = Cursors.WaitCursor;
            try
            {
                Directory.CreateDirectory(rootFolder);
                // Each Create call re-checks disk for name collisions (including ones just created by an
                // earlier iteration of this same loop), so repeated titles/dummy names get " 2", " 3", ...
                // suffixes instead of overwriting one another - see MovieStubGenerator.GetUniqueName.
                string? lastMovieFolderPath = null;
                for (int i = 0; i < count; i++)
                {
                    lastMovieFolderPath = await Task.Run(() => MovieStubGenerator.Create(rootFolder, title, year, extension, includeMetadata, dummyFilename, unsorted, progress));
                }
                progress.Report(count == 1 ? $"Done: {lastMovieFolderPath}" : $"Done: created {count} movie stub(s) in {rootFolder}");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Failed to create movie stub", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
                SetMovieControlsEnabled(true);
            }
        }

        private void btnDeleteMovieStub_Click(object sender, EventArgs e)
        {
            string title = txtMovieTitle.Text.Trim();
            string year = txtMovieYear.Text.Trim();
            string extension = cboMovieExtension.Text;
            string? dummyFilename = chkMovieUseDummyFilename.Checked ? txtMovieDummyFilename.Text.Trim() : null;
            bool unsorted = chkMovieUnsorted.Checked;

            if (string.IsNullOrEmpty(title))
            {
                MessageBox.Show(this, "Enter a movie title first.", "Media Scout Utils", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string folderName = MovieStubGenerator.GetFolderName(title, year);
            string confirmMessage = unsorted
                ? $"Delete the unsorted video file for \"{folderName}\" from the root folder?"
                : $"Delete \"{folderName}\" and everything in it?";
            DialogResult result = MessageBox.Show(this, confirmMessage, "Delete Movie Stub",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (result != DialogResult.Yes)
            {
                return;
            }

            try
            {
                MovieStubGenerator.Delete(txtMovieRootFolder.Text, title, year, extension, dummyFilename, unsorted);
                txtMovieLog.AppendText($"Deleted: {folderName}" + Environment.NewLine);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Failed to delete movie stub", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SetMovieControlsEnabled(bool enabled)
        {
            btnCreateMovieStub.Enabled = enabled;
            btnDeleteMovieStub.Enabled = enabled;
            btnQueryMovie.Enabled = enabled;
            numMovieCount.Enabled = enabled;
            chkMovieUseDummyFilename.Enabled = enabled;
            txtMovieDummyFilename.Enabled = enabled && chkMovieUseDummyFilename.Checked;
            chkMovieUnsorted.Enabled = enabled;
            chkMovieIncludeMetadata.Enabled = enabled && !chkMovieUnsorted.Checked;
        }

        #endregion

        #region TV Show Stub

        private void InitializeSeasonsGrid()
        {
            _seasonRows =
            [
                new() { Season = "1", Episodes = "10" }
            ];

            dgvSeasons.AutoGenerateColumns = false;
            dgvSeasons.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvSeasons.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            // Default SelectionMode only populates SelectedRows from a row-header click; without this,
            // clicking a data cell (the natural way to pick a row before pressing "Remove Selected Row")
            // wouldn't select anything for that button to act on.
            dgvSeasons.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvSeasons.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Season",
                HeaderText = "Season",
                DataPropertyName = nameof(SeasonStubRow.Season),
                FillWeight = 50
            });
            dgvSeasons.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Episodes",
                HeaderText = "Episodes (count, or list/ranges e.g. 1-5,20-25)",
                DataPropertyName = nameof(SeasonStubRow.Episodes),
                FillWeight = 50
            });
            dgvSeasons.DataSource = _seasonRows;
        }

        private void btnAddSeasonRow_Click(object sender, EventArgs e)
        {
            int nextSeasonNumber = _seasonRows
                .Select(row => int.TryParse(row.Season, out int number) ? number : 0)
                .DefaultIfEmpty(0)
                .Max() + 1;

            _seasonRows.Add(new SeasonStubRow { Season = nextSeasonNumber.ToString(), Episodes = "10" });
        }

        private void btnRemoveSeasonRow_Click(object sender, EventArgs e)
        {
            foreach (DataGridViewRow gridRow in dgvSeasons.SelectedRows.Cast<DataGridViewRow>().ToList())
            {
                if (gridRow.DataBoundItem is SeasonStubRow seasonRow)
                {
                    _seasonRows.Remove(seasonRow);
                }
            }
        }

        private void btnQuickFillAppend_Click(object sender, EventArgs e)
        {
            int nextSeasonNumber = _seasonRows
                .Select(row => int.TryParse(row.Season, out int number) ? number : 0)
                .DefaultIfEmpty(0)
                .Max() + 1;

            int seasonsToAdd = (int)numQuickFillSeasons.Value;
            int episodesPerSeason = (int)numQuickFillEpisodes.Value;

            for (int i = 0; i < seasonsToAdd; i++)
            {
                _seasonRows.Add(new SeasonStubRow { Season = (nextSeasonNumber + i).ToString(), Episodes = episodesPerSeason.ToString() });
            }
        }

        private void btnTVBrowseRootFolder_Click(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dialog = new()
            { Description = "Select TV Shows root folder", UseDescriptionForTitle = true })
            {
                if (Directory.Exists(txtTVRootFolder.Text))
                {
                    dialog.SelectedPath = txtTVRootFolder.Text;
                }

                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    txtTVRootFolder.Text = dialog.SelectedPath;
                }
            }
        }

        private async void btnQueryTVShow_Click(object sender, EventArgs e)
        {
            string showName = txtShowName.Text.Trim();
            if (string.IsNullOrEmpty(showName))
            {
                MessageBox.Show(this, "Enter a show name first.", "Media Scout Utils", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            SetTVControlsEnabled(false);
            Cursor = Cursors.WaitCursor;
            try
            {
                IReadOnlyList<TVShowSearchMatch> matches = await _metadataQueryService.SearchTVShowsAsync(showName);
                List<(string Display, object Tag)> items = matches
                    .Select(match => ($"{match.Name} ({match.Year})", (object)match))
                    .ToList();

                if (SearchResultsDialog.Show(this, "Select TV Show", items) is TVShowSearchMatch selected)
                {
                    IReadOnlyList<(string SeasonLabel, IReadOnlyList<int> EpisodeNumbers)> seasons =
                        await _metadataQueryService.GetSeasonEpisodesAsync(selected.TvdbId);

                    _seasonRows.Clear();
                    foreach ((string seasonLabel, IReadOnlyList<int> episodeNumbers) in seasons)
                    {
                        _seasonRows.Add(new SeasonStubRow { Season = seasonLabel, Episodes = TVShowStubGenerator.FormatEpisodeSpec(episodeNumbers) });
                    }

                    txtShowName.Text = selected.Name;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "TVDB Query Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
                SetTVControlsEnabled(true);
            }
        }

        private void chkTVUseDummyFilename_CheckedChanged(object sender, EventArgs e)
        {
            txtTVDummyFilename.Enabled = chkTVUseDummyFilename.Checked;
        }

        private void chkTVUnsorted_CheckedChanged(object sender, EventArgs e)
        {
            // series.xml/episode sidecars have no per-show or per-season folder to live in once
            // everything is flattened into one shared root, so metadata is forced off here.
            chkTVIncludeMetadata.Enabled = !chkTVUnsorted.Checked;
            if (chkTVUnsorted.Checked)
            {
                chkTVIncludeMetadata.Checked = false;
            }
        }

        // Shared by Create (always) and Delete (only when unsorted, to know which episode files to
        // remove) so the season/episode grid is parsed identically in both places.
        private List<(string SeasonLabel, IReadOnlyList<int> EpisodeNumbers)>? ParseSeasonRowsOrShowError()
        {
            try
            {
                return _seasonRows
                    .Where(row => !string.IsNullOrWhiteSpace(row.Season) && !string.IsNullOrWhiteSpace(row.Episodes))
                    .Select(row => (row.Season!, TVShowStubGenerator.ParseEpisodeSpec(row.Episodes!)))
                    .ToList();
            }
            catch (FormatException ex)
            {
                MessageBox.Show(this, ex.Message, "Invalid Episodes Value", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
        }

        private async void btnCreateTVStub_Click(object sender, EventArgs e)
        {
            string rootFolder = txtTVRootFolder.Text;
            string showName = txtShowName.Text.Trim();
            string extension = cboTVExtension.Text;
            bool includeMetadata = chkTVIncludeMetadata.Checked;
            string? dummyFilename = chkTVUseDummyFilename.Checked ? txtTVDummyFilename.Text.Trim() : null;
            bool unsorted = chkTVUnsorted.Checked;
            int count = (int)numTVCount.Value;

            if (string.IsNullOrEmpty(showName))
            {
                MessageBox.Show(this, "Enter a show name first.", "Media Scout Utils", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            List<(string SeasonLabel, IReadOnlyList<int> EpisodeNumbers)>? seasons = ParseSeasonRowsOrShowError();
            if (seasons == null)
            {
                return;
            }

            if (seasons.Count == 0)
            {
                MessageBox.Show(this, "Add at least one season row with an episode count or episode list.", "Media Scout Utils", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            int totalEpisodesPerShow = seasons.Sum(season => season.EpisodeNumbers.Count);
            progressBarTV.Minimum = 0;
            progressBarTV.Maximum = totalEpisodesPerShow * count;
            progressBarTV.Value = 0;
            txtTVLog.Clear();
            txtTVLog.AppendText($"Creating \"{showName}\": {count} show(s), {seasons.Count} season(s), {totalEpisodesPerShow} episode(s) each..." + Environment.NewLine);

            // Each Create call re-checks disk for name collisions (including ones just created by an
            // earlier iteration of this same loop), so repeated show names/dummy names get " 2", " 3",
            // ... suffixes instead of overwriting one another - see TVShowStubGenerator.GetUniqueName.
            // episodesDoneBeforeThisShow tracks how much of the overall progress bar earlier iterations
            // already accounted for, since each Create call reports its own episode count starting at 1.
            int episodesDoneBeforeThisShow = 0;
            IProgress<int> progress = new Progress<int>(episodesDoneInShow =>
                progressBarTV.Value = Math.Min(episodesDoneBeforeThisShow + episodesDoneInShow, progressBarTV.Maximum));

            SetTVControlsEnabled(false);
            Cursor = Cursors.WaitCursor;
            try
            {
                Directory.CreateDirectory(rootFolder);
                string? lastShowFolderPath = null;
                for (int i = 0; i < count; i++)
                {
                    lastShowFolderPath = await Task.Run(() => TVShowStubGenerator.Create(rootFolder, showName, seasons, extension, includeMetadata, dummyFilename, unsorted, progress));
                    episodesDoneBeforeThisShow += totalEpisodesPerShow;
                }
                txtTVLog.AppendText(count == 1 ? $"Done: {lastShowFolderPath}" + Environment.NewLine : $"Done: created {count} show stub(s) in {rootFolder}" + Environment.NewLine);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Failed to create TV show stub", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
                SetTVControlsEnabled(true);
            }
        }

        private void btnDeleteTVStub_Click(object sender, EventArgs e)
        {
            string showName = txtShowName.Text.Trim();
            string extension = cboTVExtension.Text;
            string? dummyFilename = chkTVUseDummyFilename.Checked ? txtTVDummyFilename.Text.Trim() : null;
            bool unsorted = chkTVUnsorted.Checked;

            if (string.IsNullOrEmpty(showName))
            {
                MessageBox.Show(this, "Enter a show name first.", "Media Scout Utils", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // Unsorted episodes aren't grouped under a show folder, so the current season/episode grid
            // is needed to know exactly which files to remove from the shared root.
            List<(string SeasonLabel, IReadOnlyList<int> EpisodeNumbers)>? seasons = null;
            if (unsorted)
            {
                seasons = ParseSeasonRowsOrShowError();
                if (seasons == null)
                {
                    return;
                }
            }

            string confirmMessage = unsorted
                ? $"Delete \"{showName}\"'s unsorted episode files (matching the current season grid) from the root folder?"
                : $"Delete \"{showName}\" and everything in it?";
            DialogResult result = MessageBox.Show(this, confirmMessage, "Delete TV Show Stub",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (result != DialogResult.Yes)
            {
                return;
            }

            try
            {
                TVShowStubGenerator.Delete(txtTVRootFolder.Text, showName, seasons, extension, dummyFilename, unsorted);
                txtTVLog.AppendText($"Deleted: {showName}" + Environment.NewLine);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Failed to delete TV show stub", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SetTVControlsEnabled(bool enabled)
        {
            btnCreateTVStub.Enabled = enabled;
            btnDeleteTVStub.Enabled = enabled;
            btnQueryTVShow.Enabled = enabled;
            numTVCount.Enabled = enabled;
            btnAddSeasonRow.Enabled = enabled;
            btnRemoveSeasonRow.Enabled = enabled;
            btnQuickFillAppend.Enabled = enabled;
            dgvSeasons.Enabled = enabled;
            chkTVUseDummyFilename.Enabled = enabled;
            txtTVDummyFilename.Enabled = enabled && chkTVUseDummyFilename.Checked;
            chkTVUnsorted.Enabled = enabled;
            chkTVIncludeMetadata.Enabled = enabled && !chkTVUnsorted.Checked;
        }

        #endregion
    }

    // Backs the TV Show Stub tab's editable season/episodes grid (dgvSeasons) - Season is a
    // string (not int) so it can hold either a plain season number ("1", "2025") or the literal
    // "Specials", matching TVShowStubGenerator.Create's season label convention. Episodes is likewise a
    // string rather than a count: it holds either a bare number (meaning episodes 1..N) or an explicit
    // comma-separated list/range spec (e.g. "1-5,20-25") for seasons with gaps in their real numbering -
    // see TVShowStubGenerator.ParseEpisodeSpec/FormatEpisodeSpec.
    public class SeasonStubRow
    {
        public string? Season { get; set; }
        public string? Episodes { get; set; }
    }
}
