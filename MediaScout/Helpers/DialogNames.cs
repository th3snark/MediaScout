namespace MediaScout.Helpers
{
    /// <summary>
    /// The name of every window and dialog: a hidden UI Automation id (MediaScout.Settings) and a visible title that starts
    /// "MediaScout - " and names the function. One source of truth for the XAML (x:Static), the code-behind and the UI tests,
    /// so a dialog can be found exactly and no two windows share a name. Message box captions live in <see cref="MessageCaptions"/>.
    /// </summary>
    public static class DialogNames
    {
        public const string TitlePrefix = "MediaScout - ";
        public const string IdPrefix = "MediaScout.";

        // The main window keeps the plain application title; everything else is "MediaScout - <function>".
        public const string MainId = "MediaScout.Main";
        public const string MainTitle = "MediaScout";

        /// <summary>The main window's title with the active preset: "MediaScout [Preset]", or "MediaScout [Preset *]" once its settings were changed. Bracketed, so it is never mistaken for a dialog ("MediaScout - ...").</summary>
        public static string MainTitleFor(string presetName, bool modified) => $"{MainTitle} [{presetName}{(modified ? " *" : string.Empty)}]";

        /// <summary>True for the main window's title, with or without a preset in it.</summary>
        public static bool IsMainTitle(string? title) =>
            title == MainTitle || (title is not null && title.StartsWith(MainTitle + " [", System.StringComparison.Ordinal));

        public const string SettingsId = "MediaScout.Settings";
        public const string SettingsTitle = "MediaScout - Settings";

        public const string NamingOverridesId = "MediaScout.NamingOverrides";
        public const string NamingOverridesTitle = "MediaScout - Naming Overrides";

        public const string MovieFoldersId = "MediaScout.MovieFolders";
        public const string MovieFoldersTitle = "MediaScout - Set Movie Folders";

        public const string TVFoldersId = "MediaScout.TVFolders";
        public const string TVFoldersTitle = "MediaScout - Set TV Folders";

        public const string ProcessAllMoviesId = "MediaScout.ProcessAllMovies";
        public const string ProcessAllMoviesTitle = "MediaScout - Process All Movies";

        public const string SearchResultsId = "MediaScout.SearchResults";
        public const string SearchResultsTitle = "MediaScout - Search Results";

        public const string SearchTermId = "MediaScout.SearchTerm";
        public const string SearchTermTitle = "MediaScout - Search";

        public const string SelectMovieTitleId = "MediaScout.SelectMovieTitle";
        public const string SelectMovieTitleTitle = "MediaScout - Select Movie Title";

        public const string SelectTVShowTitleId = "MediaScout.SelectTVShowTitle";
        public const string SelectTVShowTitleTitle = "MediaScout - Select TV Show Title";

        public const string SelectSubtitleId = "MediaScout.SelectSubtitle";
        public const string SelectSubtitleTitle = "MediaScout - Select Subtitle";

        public const string ManageSubtitlesId = "MediaScout.ManageSubtitles";
        public const string ManageSubtitlesTitle = "MediaScout - Manage Subtitles";

        public const string ChangePosterId = "MediaScout.ChangePoster";
        public const string ChangePosterTitle = "MediaScout - Change Poster";

        public const string ChangeBackdropId = "MediaScout.ChangeBackdrop";
        public const string ChangeBackdropTitle = "MediaScout - Change Backdrop";

        public const string ChangePersonImageId = "MediaScout.ChangePersonImage";
        public const string ChangePersonImageTitle = "MediaScout - Change Person Image";

        public const string ChangeTVBannerId = "MediaScout.ChangeTVBanner";
        public const string ChangeTVBannerTitle = "MediaScout - Change TV Banner";

        public const string SavePresetAsId = "MediaScout.SavePresetAs";
        public const string SavePresetAsTitle = "MediaScout - Save Preset As";

        public const string OpenPresetId = "MediaScout.OpenPreset";
        public const string OpenPresetTitle = "MediaScout - Open Preset";

        public const string MetadataServicesId = "MediaScout.MetadataServices";
        public const string MetadataServicesTitle = "MediaScout - Metadata Services";

        public const string CheckForUpdatesId = "MediaScout.CheckForUpdates";
        public const string CheckForUpdatesTitle = "MediaScout - Check for Updates";

        public const string AboutId = "MediaScout.About";
        public const string AboutTitle = "MediaScout - About";

        public const string CreditsId = "MediaScout.Credits";
        public const string CreditsTitle = "MediaScout - Credits";

        public const string FirstRunId = "MediaScout.FirstRun";
        public const string FirstRunTitle = "MediaScout - First Run";

        // The app's own message box (AppMessageBox). Its real title is the caller's MessageCaptions constant; this is only the
        // fallback when no caption is given.
        public const string MessageBoxId = "MediaScout.MessageBox";
        public const string MessageBoxTitle = "MediaScout - Message";
    }
}
