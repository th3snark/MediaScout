using MediaScout.Enums;

namespace MediaScout.Scouts
{
    public class MovieScoutOptions
    {
        public bool SaveXBMCMeta;
        public bool SaveMyMoviesMeta;
        public bool ImagesByNameEnabled;

        public bool GetMoviePosters;
        public bool GetMovieFilePosters;
        public bool MoveMovieFiles;

        public bool DownloadAllMoviePosters;
        public bool DownloadAllMovieBackdrops;

        public bool RenameMovieFiles;
        public string? MovieFileNameFormat;
        public string? MovieFolderNameFormat;

        public string[]? AllowedFileTypes;
        public string[]? AllowedSubtitles;
        public SubtitleStorageLocation SubtitleStorageLocation;
        public string? CustomSubtitleFolder;

        public bool DownloadSubtitles;
        public string[]? SubtitleLanguages;
        public bool DownloadForcedSubtitles;
        public bool DownloadSdhSubtitles;
        public bool AutoSelectSubtitle;
        public bool SubtitleExcludeMachineTranslated;

        public bool ForceUpdate;
        public bool OverWriteFiles;

        public bool SaveMovieActors;
        public bool SaveMovieCrew;

        public bool FetchTechnicalInfo;

        public string? FileNameReplaceChar;

        // A copy with a title's naming overrides laid over the global formats; blank override = inherit.
        public MovieScoutOptions WithOverrides(MediaScout.Models.TitleOverrides overrides)
        {
            MovieScoutOptions copy = (MovieScoutOptions)MemberwiseClone();
            copy.MovieFolderNameFormat = MediaScout.Helpers.TitleOverridesStore.Clean(overrides.MovieFolderNameFormat) ?? MovieFolderNameFormat;
            copy.MovieFileNameFormat = MediaScout.Helpers.TitleOverridesStore.Clean(overrides.MovieFileNameFormat) ?? MovieFileNameFormat;
            return copy;
        }
    }
}
