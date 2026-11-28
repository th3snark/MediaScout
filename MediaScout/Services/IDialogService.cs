using System.Collections.Generic;
using MediaScout.GUITypes;
using MediaScout.MetadataService.OpenSubtitles.Model;
using MediaScout.Models;
using MediaScout.Models.XML;

namespace MediaScout.Services
{
    public interface IDialogService
    {
        bool TryShowSaveFileDialog(string suggestedFileName, string filter, string defaultExt, out string? filePath);

        void ShowError(string message);

        bool ShowConfirmation(string message);

        /// <summary>Asks whether to delete metadata and images; the answer is No unless the user picks Yes.</summary>
        bool ConfirmStrip(string message);

        (DecisionType Decision, string? Term, string? Year, string? IdOrSlug) ShowSearchTermPrompt(
            string searchObjectName, string? term, string? year, bool forced, bool canUserSkip, bool isMovieSearch, string? idOrSlug);

        (DecisionType Decision, object? Selected) ShowSearchResultSelection(
            string searchObjectName, object[]? results, bool isMovieSelection, bool canUserSkip);

        string? ShowTitleSelection(MovieXML movieXml);

        string? ShowTitleSelection(TVShowXML tvShowXml);

        (ImageWindowDecisionbType Decision, PosterXML? SelectedPosterXML, Poster? SelectedPoster) ShowChangeImageDialog(
            string directory, string id, bool isMovie, int seasonNumber, bool isPosterDialog);

        (bool DownloadAll, PosterXML? SelectedPoster) ShowChangeTVBannerDialog(string tvShowID, int seasonNumber);

        (ImageWindowDecisionbType Decision, PersonXML? SelectedActor, PosterXML? SelectedPosterXML, Poster? SelectedPoster) ShowChangePersonImageDialog(
            string id, string? actorsName, string? actorsID, bool isMovieActor);

        Subtitle? ShowSubtitleSelection(string itemName, IEnumerable<Subtitle> results);

        void ShowSubtitleManagement(TranscriptContext context, string videoFilePath, string sidecarDirectory, string[] allowedSubtitleExtensions, bool isUsingCustomFolder);
    }
}
