using MediaScout.Enums;

namespace MediaScout.Scouts
{
    /// <summary>What a TV scout is allowed to do and how it names things; one copy is built from the user's settings per run.</summary>
    public class TVScoutOptions
    {
        public bool SaveXBMCMeta { get; set; }
        public bool SaveMyMoviesMeta { get; set; }
        public bool ImagesByNameEnabled { get; set; }

        public bool GetSeriesPosters { get; set; }
        public bool GetSeasonPosters { get; set; }
        public bool GetEpisodePosters { get; set; }
        public bool MoveTVFiles { get; set; }

        public string? SeasonFolderName { get; set; }
        public string? SpecialsFolderName { get; set; }
        public string? SeasonNameFormat { get; set; }
        public string? SpecialNameFormat { get; set; }
        public bool DownloadAllTVPosters { get; set; }
        public bool DownloadAllTVBackdrops { get; set; }
        public bool DownloadAllTVBanners { get; set; }
        public bool DownloadAllTVSeasonPosters { get; set; }
        public bool DownloadAllTVSeasonBackdrops { get; set; }
        public bool DownloadAllTVSeasonBanners { get; set; }

        public bool RenameFiles { get; set; }
        public string? TVFileNameFormat { get; set; }
        public string? TVFolderNameFormat { get; set; }
        /// <summary>Padding of the season number in the TV file name format.</summary>
        public int SeasonNumZeroPadding { get; set; }
        /// <summary>Padding of the season number in the season and special folder name formats.</summary>
        public int SeasonFolderNumZeroPadding { get; set; }
        public int EpisodeNumZeroPadding { get; set; }

        public string[]? AllowedFileTypes { get; set; }
        public string[]? AllowedSubtitles { get; set; }
        public SubtitleStorageLocation SubtitleStorageLocation { get; set; }
        public string? CustomSubtitleFolder { get; set; }

        public bool DownloadSubtitles { get; set; }
        public string[]? SubtitleLanguages { get; set; }
        public bool DownloadForcedSubtitles { get; set; }
        public bool DownloadSdhSubtitles { get; set; }
        public bool AutoSelectSubtitle { get; set; }
        public bool SubtitleExcludeMachineTranslated { get; set; }

        public bool ForceUpdate { get; set; }
        public bool OverWriteFiles { get; set; }

        public bool SaveTVActors { get; set; }
        public bool SaveTVCrew { get; set; }

        public bool FetchTechnicalInfo { get; set; }

        public string? FileNameReplaceChar { get; set; }

        public string? Language { get; set; }

        // A copy with a title's naming overrides laid over the global formats; blank override = inherit.
        public TVScoutOptions WithOverrides(MediaScout.Models.TitleOverrides overrides)
        {
            TVScoutOptions copy = (TVScoutOptions)MemberwiseClone();
            copy.TVFolderNameFormat = MediaScout.Helpers.TitleOverridesStore.Clean(overrides.TVFolderNameFormat) ?? TVFolderNameFormat;
            copy.SeasonNameFormat = MediaScout.Helpers.TitleOverridesStore.Clean(overrides.SeasonNameFormat) ?? SeasonNameFormat;
            copy.SpecialNameFormat = MediaScout.Helpers.TitleOverridesStore.Clean(overrides.SpecialNameFormat) ?? SpecialNameFormat;
            copy.TVFileNameFormat = MediaScout.Helpers.TitleOverridesStore.Clean(overrides.TVFileNameFormat) ?? TVFileNameFormat;
            return copy;
        }
    }
}
