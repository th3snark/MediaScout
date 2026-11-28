using System;
using MediaScout.Helpers;
using MediaScout.MetadataService.OpenSubtitles;
using MediaScout.MetadataService.TMDB.v3;

namespace MediaScout.Scouts
{
    public class MovieScoutFactory : IMovieScoutFactory
    {
        private readonly ITMDBMetadataService _tmdbService;
        private readonly IOpenSubtitlesMetadataService _openSubtitlesService;
        private readonly ImageDownloadHelper _imageDownloadHelper;
        private readonly SubtitleDownloadHelper _subtitleDownloadHelper;

        public MovieScoutFactory(ITMDBMetadataService tmdbService, IOpenSubtitlesMetadataService openSubtitlesService, ImageDownloadHelper imageDownloadHelper, SubtitleDownloadHelper subtitleDownloadHelper)
        {
            _tmdbService = tmdbService;
            _openSubtitlesService = openSubtitlesService;
            _imageDownloadHelper = imageDownloadHelper;
            _subtitleDownloadHelper = subtitleDownloadHelper;
        }

        public MovieScout Create(MediaScoutMessage.Message message)
        {
            MovieScoutOptions movieScoutOptions = new()
            {
                GetMoviePosters = Properties.Settings.Default.GetMoviePosters,
                GetMovieFilePosters = Properties.Settings.Default.GetMovieFilePosters,
                MoveMovieFiles = Properties.Settings.Default.MoveMovieFiles,

                DownloadAllMoviePosters = Properties.Settings.Default.DownloadAllMoviePosters,
                DownloadAllMovieBackdrops = Properties.Settings.Default.DownloadAllMovieBackdrops,

                SaveMovieActors = Properties.Settings.Default.SaveMovieActors,
                SaveMovieCrew = Properties.Settings.Default.SaveMovieCrew,

                FetchTechnicalInfo = Properties.Settings.Default.FetchTechnicalInfo,

                RenameMovieFiles = Properties.Settings.Default.RenameMovieFiles,
                MovieFileNameFormat = Properties.Settings.Default.MovieFileNameFormat,
                MovieFolderNameFormat = Properties.Settings.Default.MovieFolderNameFormat,

                AllowedFileTypes = AllowedFileTypes.Parse(Properties.Settings.Default.AllowedFileTypes),
                AllowedSubtitles = Properties.Settings.Default.AllowedSubtitles.Split(';'),
                SubtitleStorageLocation = SubtitleSidecarHelper.ParseStorageLocation(Properties.Settings.Default.SubtitleStorageLocation),
                CustomSubtitleFolder = Properties.Settings.Default.CustomSubtitleFolder,

                DownloadSubtitles = Properties.Settings.Default.DownloadMovieSubtitles,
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

                FileNameReplaceChar = FileSystemHelper.DecodeFilenameReplaceChar(Properties.Settings.Default.FileNameReplaceChar)
            };

            return new MovieScout(movieScoutOptions, message, Properties.Settings.Default.ImagesByNameLocation, _tmdbService, _openSubtitlesService, _imageDownloadHelper, _subtitleDownloadHelper);
        }
    }
}
