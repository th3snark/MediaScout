using System;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaScout.Helpers;
using MediaScout.Models;

namespace MediaScout.ViewModels.Dialogs
{
    /// <summary>
    /// Edits the per-title naming overrides sidecar (see <see cref="TitleOverridesStore"/>) for one already-matched TV show or
    /// movie. A blank format inherits the global one. Saved overrides are bound to the current match ID, so they only apply while
    /// the folder stays matched to this same series or movie.
    /// </summary>
    public sealed partial class TitleOverridesViewModel : DialogViewModel
    {
        private readonly string _folderPath;
        private readonly string _matchedId;
        private readonly string _titleName;
        private readonly NamingPreviewSample _sample;
        private readonly Action<string> _showError;
        private readonly Func<string, bool> _confirm;

        /// <param name="showError">Reports a file error (the sidecar could not be written) to the user.</param>
        /// <param name="confirm">Asks a Yes/No question (No the default); true when answered Yes. Clear Overrides asks it first.</param>
        public TitleOverridesViewModel(string titleName, string folderPath, string matchedId, bool isTv, NamingPreviewSample sample, Action<string> showError, Func<string, bool> confirm)
        {
            _titleName = titleName;
            _folderPath = folderPath;
            _matchedId = matchedId;
            _sample = sample;
            _showError = showError;
            _confirm = confirm;
            IsTv = isTv;

            Intro = $"Naming formats used only for \"{titleName}\" instead of the global ones in Settings. Leave a box blank to use the global format.";
            TokenHelp = isTv
                ? "Folder: {0} Series Name, {1} Year, {2} {tvdb-ID} tag, {3} [tvdbid-ID] tag.   Season/Specials: {0} Series Name, {1} Season Number, {2} Start Year, {3} End Year, {4} Season Name.   " +
                  "File: {0} Series Name, {1} Season, {2} Episode Name, {3} Episode, {9} Year."
                : "{0} Title, {1} Year, {2} Resolution, {3} Video Codec, {4} Aspect Ratio, {5} Audio Codec, {6} Audio Channels, {7} {tmdb-ID} tag, {8} [tmdbid-ID] tag.";

            TitleOverrides? existing = TitleOverridesStore.Load(folderPath);
            if (existing != null)
            {
                FolderFormat = (isTv ? existing.TVFolderNameFormat : existing.MovieFolderNameFormat) ?? string.Empty;
                SeasonFormat = existing.SeasonNameFormat ?? string.Empty;
                SpecialFormat = existing.SpecialNameFormat ?? string.Empty;
                FileFormat = (isTv ? existing.TVFileNameFormat : existing.MovieFileNameFormat) ?? string.Empty;

                if (TitleOverridesStore.Evaluate(existing, matchedId) == TitleOverridesStore.Status.InactiveDifferentMatch)
                {
                    InactiveNotice = $"These overrides were saved for a different match ({existing.TitleAtSave ?? existing.MatchedId}) and are currently ignored. Saving will apply them to this match instead.";
                }
            }

            if (sample.YearsApproximate && isTv)
            {
                PreviewNote = "Season and Specials years in the previews are samples until the show's episodes have been loaded.";
            }

            RefreshPreviews();
        }

        public bool IsTv { get; }

        public string Intro { get; }

        public string TokenHelp { get; }

        public string? InactiveNotice { get; }

        public bool HasInactiveNotice => !string.IsNullOrEmpty(InactiveNotice);

        public string? PreviewNote { get; }

        public bool HasPreviewNote => !string.IsNullOrEmpty(PreviewNote);

        [ObservableProperty]
        public partial string FolderFormat { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string SeasonFormat { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string SpecialFormat { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string FileFormat { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string FolderPreview { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string SeasonPreview { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string SpecialPreview { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string FilePreview { get; set; } = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasSeasonWarning))]
        public partial string? SeasonWarning { get; set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasSpecialWarning))]
        public partial string? SpecialWarning { get; set; }

        public bool HasSeasonWarning => !string.IsNullOrEmpty(SeasonWarning);

        public bool HasSpecialWarning => !string.IsNullOrEmpty(SpecialWarning);

        partial void OnFolderFormatChanged(string value) => RefreshPreviews();

        partial void OnSeasonFormatChanged(string value) => RefreshPreviews();

        partial void OnSpecialFormatChanged(string value) => RefreshPreviews();

        partial void OnFileFormatChanged(string value) => RefreshPreviews();

        // Shows what each format produces for this title. A blank box previews the global format (which is what will actually be
        // used); a filled box shows its result with the global one for comparison.
        private void RefreshPreviews()
        {
            var settings = Properties.Settings.Default;

            if (IsTv)
            {
                FolderPreview = Describe(FolderFormat, settings.TVFolderNameFormat, _sample.PreviewTvFolder, _sample.CurrentFolderName);
                SeasonPreview = Describe(SeasonFormat, settings.SeasonNameFormat, _sample.PreviewSeason);
                SpecialPreview = Describe(SpecialFormat, settings.SpecialNameFormat, _sample.PreviewSpecials);
                FilePreview = Describe(FileFormat, settings.TVFileNameFormat, _sample.PreviewTvFile);

                // Only an override can be at fault here - the global formats are Settings' own business.
                SeasonWarning = string.IsNullOrWhiteSpace(SeasonFormat) ? null : _sample.SeasonDetectionWarning(SeasonFormat.Trim());
                SpecialWarning = string.IsNullOrWhiteSpace(SpecialFormat) ? null : _sample.SpecialsDetectionWarning(SpecialFormat.Trim());
            }
            else
            {
                FolderPreview = Describe(FolderFormat, settings.MovieFolderNameFormat, _sample.PreviewMovieFolder, _sample.CurrentFolderName);
                FilePreview = Describe(FileFormat, settings.MovieFileNameFormat, _sample.PreviewMovieFile);
            }
        }

        private static string Describe(string overrideFormat, string globalFormat, Func<string, string> preview, string? currentFolderName = null)
        {
            string global = NamingPreviewSample.Safe(() => preview(globalFormat));
            string text;
            if (string.IsNullOrWhiteSpace(overrideFormat))
            {
                text = $"Ex: {global}  (global)";
            }
            else
            {
                text = $"Ex: {NamingPreviewSample.Safe(() => preview(overrideFormat.Trim()))}  (global: {global})";
            }

            return currentFolderName == null ? text : $"{text}   -   on disk now: {currentFolderName}";
        }

        [RelayCommand]
        private void Save()
        {
            // Preserve the other media type's fields if this folder's sidecar somehow carries them.
            TitleOverrides overrides = TitleOverridesStore.Load(_folderPath) ?? new TitleOverrides();
            overrides.MatchedId = _matchedId;
            overrides.TitleAtSave = _titleName;

            string? folder = TitleOverridesStore.Clean(FolderFormat.Trim());
            string? file = TitleOverridesStore.Clean(FileFormat.Trim());
            if (IsTv)
            {
                overrides.TVFolderNameFormat = folder;
                overrides.SeasonNameFormat = TitleOverridesStore.Clean(SeasonFormat.Trim());
                overrides.SpecialNameFormat = TitleOverridesStore.Clean(SpecialFormat.Trim());
                overrides.TVFileNameFormat = file;
            }
            else
            {
                overrides.MovieFolderNameFormat = folder;
                overrides.MovieFileNameFormat = file;
            }

            Persist(overrides);
        }

        // Asks first, like the Clear Naming Overrides menu items, and sends the file to the Recycle Bin. With no file there is
        // nothing to remove, so it just closes.
        [RelayCommand]
        private void Clear()
        {
            if (TitleOverridesStore.Load(_folderPath) is null)
            {
                Close(true);
                return;
            }

            if (_confirm($"Remove the naming overrides for \"{_titleName}\"?{Environment.NewLine}{Environment.NewLine}" +
                         "Folders and files that are already renamed stay as they are; the next Process uses your global formats. " +
                         "The override file goes to the Recycle Bin."))
            {
                Persist(new TitleOverrides());
            }
        }

        /// <summary>Whether a removed overrides file goes to the Recycle Bin (always, in the app); tests turn it off.</summary>
        public bool RecycleRemovedFile { get; init; } = true;

        // Saving every box blank removes the file, through the Recycle Bin like any other clear.
        private void Persist(TitleOverrides overrides)
        {
            try
            {
                if (overrides.IsEmpty)
                {
                    TitleOverridesStore.Clear(_folderPath, RecycleRemovedFile);
                }
                else
                {
                    TitleOverridesStore.Save(_folderPath, overrides);
                }

                Close(true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _showError(ex.Message);
            }
        }
    }
}
