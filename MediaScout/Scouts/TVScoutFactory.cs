using System;
using MediaScout.Helpers;
using MediaScout.MetadataService.OpenSubtitles;
using MediaScout.MetadataService.TMDB.v3;
using MediaScout.MetadataService.TVDB.v4;

namespace MediaScout.Scouts
{
    public class TVScoutFactory : ITVScoutFactory
    {
        private readonly ITVDBMetadataService _tvdbService;
        private readonly ITMDBMetadataService _tmdbService;
        private readonly IOpenSubtitlesMetadataService _openSubtitlesService;
        private readonly ImageDownloadHelper _imageDownloadHelper;
        private readonly SubtitleDownloadHelper _subtitleDownloadHelper;

        public TVScoutFactory(ITVDBMetadataService tvdbService, ITMDBMetadataService tmdbService, IOpenSubtitlesMetadataService openSubtitlesService, ImageDownloadHelper imageDownloadHelper, SubtitleDownloadHelper subtitleDownloadHelper)
        {
            _tvdbService = tvdbService;
            _tmdbService = tmdbService;
            _openSubtitlesService = openSubtitlesService;
            _imageDownloadHelper = imageDownloadHelper;
            _subtitleDownloadHelper = subtitleDownloadHelper;
        }

        public TVScout Create(MediaScoutMessage.Message message)
        {
            TVScoutOptions tvScoutOptions = new()
            {
                GetSeriesPosters = Properties.Settings.Default.GetSeriesPosters,
                GetSeasonPosters = Properties.Settings.Default.GetSeasonPosters,
                GetEpisodePosters = Properties.Settings.Default.GetEpisodePosters,
                MoveTVFiles = Properties.Settings.Default.MoveTVFiles,

                SeasonFolderName = Properties.Settings.Default.SeasonFolderName,
                SpecialsFolderName = Properties.Settings.Default.SpecialsFolderName,
                SeasonNameFormat = Properties.Settings.Default.SeasonNameFormat,
                SpecialNameFormat = Properties.Settings.Default.SpecialNameFormat,
                DownloadAllTVPosters = Properties.Settings.Default.DownloadAllTVPosters,
                DownloadAllTVBackdrops = Properties.Settings.Default.DownloadAllTVBackdrops,
                DownloadAllTVBanners = Properties.Settings.Default.DownloadAllTVBanners,
                DownloadAllTVSeasonPosters = Properties.Settings.Default.DownloadAllTVSeasonPosters,
                DownloadAllTVSeasonBackdrops = Properties.Settings.Default.DownloadAllTVSeasonBackdrops,
                DownloadAllTVSeasonBanners = Properties.Settings.Default.DownloadAllTVSeasonBanners,

                SaveTVActors = Properties.Settings.Default.SaveTVActors,
                SaveTVCrew = Properties.Settings.Default.SaveTVCrew,

                FetchTechnicalInfo = Properties.Settings.Default.FetchTVTechnicalInfo,

                RenameFiles = Properties.Settings.Default.RenameTVFiles,
                TVFileNameFormat = Properties.Settings.Default.TVFileNameFormat,
                TVFolderNameFormat = Properties.Settings.Default.TVFolderNameFormat,
                SeasonNumZeroPadding = int.TryParse(Properties.Settings.Default.SeasonNumZeroPadding, out int seasonNumZeroPadding) ? seasonNumZeroPadding : 0,
                SeasonFolderNumZeroPadding = int.TryParse(Properties.Settings.Default.SeasonFolderNumZeroPadding, out int seasonFolderNumZeroPadding) ? seasonFolderNumZeroPadding : 0,
                EpisodeNumZeroPadding = int.TryParse(Properties.Settings.Default.EpisodeNumZeroPadding, out int episodeNumZeroPadding) ? episodeNumZeroPadding : 2,

                AllowedFileTypes = AllowedFileTypes.Parse(Properties.Settings.Default.AllowedFileTypes),
                AllowedSubtitles = Properties.Settings.Default.AllowedSubtitles.Split(';'),
                SubtitleStorageLocation = SubtitleSidecarHelper.ParseStorageLocation(Properties.Settings.Default.SubtitleStorageLocation),
                CustomSubtitleFolder = Properties.Settings.Default.CustomSubtitleFolder,

                DownloadSubtitles = Properties.Settings.Default.DownloadTVSubtitles,
                SubtitleLanguages = Properties.Settings.Default.SubtitleLanguages.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                DownloadForcedSubtitles = Properties.Settings.Default.DownloadForcedSubtitles,
                DownloadSdhSubtitles = Properties.Settings.Default.DownloadSdhSubtitles,
                AutoSelectSubtitle = Properties.Settings.Default.AutoSelectSubtitle,
                SubtitleExcludeMachineTranslated = Properties.Settings.Default.SubtitleExcludeMachineTranslated,

                ForceUpdate = Properties.Settings.Default.ForceUpdate,
                OverWriteFiles = Properties.Settings.Default.OverWriteFiles,
                SaveXBMCMeta = Properties.Settings.Default.SaveXBMCMeta,
                SaveMyMoviesMeta = Properties.Settings.Default.SaveMyMoviesMeta,
                ImagesByNameEnabled = Properties.Settings.Default.ImagesByNameEnabled,

                FileNameReplaceChar = FileSystemHelper.DecodeFilenameReplaceChar(Properties.Settings.Default.FileNameReplaceChar),

                Language = LanguageHelper.GetLanguageAbbreviation()
            };

            return new TVScout(tvScoutOptions, message, Properties.Settings.Default.ImagesByNameLocation, _tvdbService, _tmdbService, _openSubtitlesService, _imageDownloadHelper, _subtitleDownloadHelper);
        }
    }
}
