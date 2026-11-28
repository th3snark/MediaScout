using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaScout.Services;

namespace MediaScout.ViewModels.Dialogs
{
    /// <summary>Choose a poster or a backdrop for a movie, show or season: from what the online sources list, or from the images already in its folder.</summary>
    public sealed class ChangeImageViewModel : ImageChoiceViewModel
    {
        private readonly IPosterListService _posterList;
        private readonly string _folderPath;
        private readonly string _id;
        private readonly bool _isMovie;
        private readonly int _seasonNumber;

        public ChangeImageViewModel(
            string folderPath, string id, bool isMovie, int seasonNumber, bool isPosterDialog, IPosterListService posterList,
            Func<string, bool> confirm, Action<string> showError, Func<IReadOnlyList<string>?> pickImageFiles)
            : base(confirm, showError, pickImageFiles)
        {
            _folderPath = folderPath;
            _id = id;
            _isMovie = isMovie;
            _seasonNumber = seasonNumber;
            _posterList = posterList;
            IsPosterDialog = isPosterDialog;
        }

        /// <summary>True for posters, false for backdrops.</summary>
        public bool IsPosterDialog { get; }

        public string ChooseButtonText => IsPosterDialog ? "Select Poster" : "Select Backdrop";

        protected override string NoRemoteMessage => IsPosterDialog ? "No Posters Found" : "No Backdrops Found";

        protected override string NoLocalMessage => IsPosterDialog ? "No Local Posters found" : "No Local Backdrops found";

        public override async Task LoadAsync(CancellationToken cancellationToken)
        {
            // Local files first, so there is something to offer while the online lists are still coming.
            string[] prefixes = IsPosterDialog ? ["folder"] : ["fanart", "backdrop"];
            foreach (string prefix in prefixes)
            {
                AddLocalFiles(LocalFilesStartingWith(_folderPath, prefix));
            }

            RefreshLocalStatus();
            OfferFirstLocalImage();

            try
            {
                MediaScout.Models.XML.PosterXML[]? found = _isMovie
                    ? await _posterList.GetMoviePostersAsync(_id, backdrop: !IsPosterDialog, cancellationToken)
                    : await _posterList.GetTvPostersAsync(_id, _seasonNumber, backdrop: !IsPosterDialog, cancellationToken);
                ShowRemote(found);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // The dialog was closed while the list was still loading.
            }
        }
    }
}
