using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediaScout.MetadataMapping;
using MediaScout.MetadataService.TMDB.v3;
using MediaScout.MetadataService.TVDB.v4;
using MediaScout.Models.XML;

namespace MediaScout.ViewModels.Dialogs
{
    /// <summary>Choose a picture for a cast or crew member: from TMDB's pictures of them (and, for TV, the TVDB one), or from a file of the user's own.</summary>
    public sealed class ChangePersonImageViewModel : ImageChoiceViewModel
    {
        private readonly string _id;
        private readonly string? _actorsName;
        private readonly bool _isMovieActor;
        private readonly ITMDBMetadataService _tmdbService;
        private readonly ITVDBMetadataService _tvdbService;
        private string? _actorsId;

        public ChangePersonImageViewModel(
            string id, string? actorsName, string? actorsId, bool isMovieActor, ITMDBMetadataService tmdbService, ITVDBMetadataService tvdbService,
            Func<string, bool> confirm, Action<string> showError, Func<IReadOnlyList<string>?> pickImageFiles)
            : base(confirm, showError, pickImageFiles)
        {
            _id = id;
            _actorsName = actorsName;
            _actorsId = actorsId;
            _isMovieActor = isMovieActor;
            _tmdbService = tmdbService;
            _tvdbService = tvdbService;
        }

        /// <summary>The person the pictures are for, once found by name (when the caller did not already know them).</summary>
        public PersonXML? SelectedActor { get; private set; }

        public string ChooseToolTip => $"Use the selected image for {_actorsName}";

        // TV actors' "Download All" would need to re-derive the same TVDB-thumb + TMDB name-search gallery LoadAsync builds - nothing
        // currently does that outside this dialog, so the TV Shows handler has no real gallery to download. It stays off.
        public string? DownloadAllToolTip => _isMovieActor ? null : "Download All is only available for Movie cast/crew";

        protected override string NoRemoteMessage => "No Images Found";

        protected override string NoLocalMessage => "Add Local Images";

        protected override string InitialLocalStatus => "Add Local Images";

        protected override bool DownloadAllAllowed => _isMovieActor;

        public override async Task LoadAsync(CancellationToken cancellationToken)
        {
            try
            {
                if (_actorsId == null)
                {
                    List<PersonXML> people;
                    if (_isMovieActor)
                    {
                        var page = await _tmdbService.SearchPersonAsync(_actorsName!, cancellationToken: cancellationToken);
                        people = [.. page.Results.Select(p => new PersonXML { ID = p.Id.ToString(), Name = p.Name, Thumb = p.ProfilePath })];
                    }
                    else
                    {
                        var series = await _tvdbService.GetSeriesExtendedByIdAsync(long.Parse(_id), cancellationToken: cancellationToken);
                        people = series.ToTvShowXml().Persons;
                    }

                    SelectedActor = people.FirstOrDefault(person => _actorsName == person.Name);
                }

                PosterXML[]? images = null;
                if (SelectedActor != null)
                {
                    _actorsId = SelectedActor.ID;
                    images = _isMovieActor
                        ? [.. (await _tmdbService.GetPersonImagesAsync(int.Parse(_actorsId!), cancellationToken)).ToPersonImageList()]
                        : await TvActorImagesAsync(SelectedActor, cancellationToken);
                }

                ShowRemote(images);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // The dialog was closed while the list was still loading.
            }
        }

        // The TVDB thumb as an image of its own, then whatever TMDB has under the same name.
        private async Task<PosterXML[]> TvActorImagesAsync(PersonXML actor, CancellationToken cancellationToken)
        {
            List<PosterXML> images = [new PosterXML { PosterUri = actor.Thumb, Resolution = "Unknown Resolution" }];

            var page = await _tmdbService.SearchPersonAsync(actor.Name!, cancellationToken: cancellationToken);
            var first = page.Results.FirstOrDefault();
            if (first != null)
            {
                images.AddRange((await _tmdbService.GetPersonImagesAsync(first.Id, cancellationToken)).ToPersonImageList());
            }

            return [.. images];
        }
    }
}
