using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.GUITypes;
using MediaScout.Helpers;
using MediaScout.Messages;
using MediaScout.MetadataMapping;
using MediaScout.MetadataService.TMDB.v3;
using MediaScout.MetadataService.TVDB.v4;
using MediaScout.Models;
using MediaScout.Models.XML;

namespace MediaScout.Services
{
    public class MetadataSearchService : IMetadataSearchService
    {
        private readonly ITMDBMetadataService _tmdbService;
        private readonly ITVDBMetadataService _tvdbService;
        private readonly IDialogService _dialogService;
        private readonly IMessenger _messenger;

        // Set at the top of each public entry point below, from that method's own parameters, and
        // read automatically by Log(...) - safe as a mutable field (rather than a parameter threaded
        // through every Log call) only because OperationsEngine's single-flight gate guarantees at
        // most one Process/Fetch/Strip/Change-* operation runs application-wide at a time, even
        // though this service is a DI singleton shared by both the Movie and TV Show ViewModels.
        private TranscriptContext _context = TranscriptContext.None;

        public MetadataSearchService(ITMDBMetadataService tmdbService, ITVDBMetadataService tvdbService, IDialogService dialogService, IMessenger messenger)
        {
            _tmdbService = tmdbService;
            _tvdbService = tvdbService;
            _dialogService = dialogService;
            _messenger = messenger;
        }

        private void Log(string text, MediaScoutMessage.MessageType type) =>
            _messenger.Send(new TranscriptLineMessage(text, type, _context));

        public async Task<SearchResultsDecision> SearchForIdAsync(object item, bool isMovie, string searchObjectName, string? searchTerm, bool canUserSkip, bool forceEnterSearchTerm, CancellationToken cancellationToken = default)
        {
            SearchResultsDecision searchResultsDecision = new();

            Movie? movie = null;
            TVShow? tvShow = null;

            // The name as given (a folder's or, for a loose file, the file's), before the loaded title replaces it below: it is where
            // an ID tag such as "{tmdb-603}" would be.
            string nameAsGiven = searchObjectName;

            if (isMovie)
            {
                movie = item as Movie;
                _context = new TranscriptContext(TranscriptMediaType.Movie, movie!.Name, FolderPath: movie.FolderPath);
            }
            else
            {
                tvShow = item as TVShow;
                _context = new TranscriptContext(TranscriptMediaType.TVShow, tvShow!.Name, FolderPath: tvShow.FolderPath);
            }

            // Load any existing metadata up front, even when the user always enters the search term.
            // An item that was selected in the list has already been loaded, so its Name is the real
            // title; one reached by Process All has not, and would otherwise be searched for and shown
            // by its raw folder name (with the year the Folder Format added).
            if (isMovie)
            {
                if (movie!.ID == null)
                {
                    movie.Load();
                }

                searchObjectName = movie.Name ?? searchObjectName;
            }
            else
            {
                if (tvShow!.ID == null)
                {
                    tvShow.Load();
                }

                searchObjectName = tvShow.Name ?? searchObjectName;
            }

            //Try to load ID from the metadata file if it exist
            if (!forceEnterSearchTerm)
            {
                if (isMovie)
                {
                    if (movie!.ID == null)
                    {
                        movie.Load();
                    }

                    if (movie.HasMetadata || movie.ID != null)
                    {
                        searchResultsDecision.SelectedName = movie.Name;
                        searchResultsDecision.SelectedID = movie.ID;
                    }
                }
                else
                {
                    if (tvShow!.ID == null)
                    {
                        tvShow.Load();
                    }

                    if (tvShow.HasMetadata || tvShow.ID != null)
                    {
                        searchResultsDecision.SelectedName = tvShow.Name;
                        searchResultsDecision.SelectedID = tvShow.ID;
                    }
                }
            }

            // An ID tag in the folder or file name ("{tmdb-603}", "[tvdbid-81189]") is the user's own choice of match, made the way
            // Kodi, Plex, Jellyfin and Emby read it: used as it is, without a search or a question, once the site confirms the ID.
            if (searchResultsDecision.SelectedID == null
                && await IdFromNameTagsAsync(isMovie, [nameAsGiven, isMovie ? movie!.FolderName : tvShow!.FolderName], cancellationToken) is { } tagged)
            {
                searchResultsDecision.SelectedID = tagged.Id;
                searchResultsDecision.SelectedName = tagged.Name;
                return searchResultsDecision;
            }

            //The GUIType doesn't have an ID (ie, if the metadata hasn't been fetched before)
            if (searchResultsDecision.SelectedID == null)
            {
                if (searchTerm == null)
                {
                    if (isMovie)
                    {
                        searchTerm = movie!.HasMetadata ? movie.SearchTerm : movie.GetSearchTerm();
                    }
                    else
                    {
                        searchTerm = tvShow!.HasMetadata ? tvShow.SearchTerm : tvShow.GetSearchTerm();
                    }
                }

                searchResultsDecision.SearchTerm = searchTerm;

                if (forceEnterSearchTerm)
                {
                    searchResultsDecision = await PromptForSearchTermAsync(searchObjectName, searchResultsDecision.SearchTerm, searchResultsDecision.SearchYear ?? KnownYear(item, isMovie), KnownId(item, isMovie), isMovie, true, canUserSkip, cancellationToken);
                }
                else
                {
                    if (isMovie)
                    {
                        searchResultsDecision.Results = await SearchMoviesAsync(searchResultsDecision.SearchTerm, searchResultsDecision.SearchYear, cancellationToken);
                    }
                    else
                    {
                        searchResultsDecision.Results = await SearchTVShowsAsync(searchResultsDecision.SearchTerm, searchResultsDecision.SearchYear, cancellationToken);
                    }
                }

                if (searchResultsDecision.Decision == DecisionType.Continue)
                {
                    if (searchResultsDecision.Results == null || searchResultsDecision.Results.Length == 0)
                    {
                        searchResultsDecision = await PromptForSearchTermAsync(searchObjectName, searchResultsDecision.SearchTerm, searchResultsDecision.SearchYear ?? KnownYear(item, isMovie), searchResultsDecision.SearchIdOrSlug ?? KnownId(item, isMovie), isMovie, false, canUserSkip, cancellationToken);
                    }

                    if (searchResultsDecision.Decision == DecisionType.Continue)
                    {
                        if (Properties.Settings.Default.SilentMode)
                        {
                            if (isMovie)
                            {
                                SearchResultRanker.SetBestMatchOnTopInMovieResults(searchResultsDecision.Results, movie, searchResultsDecision.SearchTerm);
                            }
                            else
                            {
                                SearchResultRanker.SetBestMatchOnTopInTVShowResults(searchResultsDecision.Results, tvShow, searchResultsDecision.SearchTerm);
                            }

                            searchResultsDecision = GetSelectedIDAndName(searchResultsDecision, isMovie, 0);
                        }
                        else
                        {
                            if (isMovie)
                            {
                                SearchResultRanker.SetBestMatchOnTopInMovieResults(searchResultsDecision.Results, movie, searchResultsDecision.SearchTerm);
                            }
                            else
                            {
                                SearchResultRanker.SetBestMatchOnTopInTVShowResults(searchResultsDecision.Results, tvShow, searchResultsDecision.SearchTerm);
                            }

                            searchResultsDecision = await PromptForSelectionAsync(searchObjectName, searchResultsDecision, item, isMovie, canUserSkip, cancellationToken);
                        }
                    }

                    if (searchResultsDecision.SelectedName != null)
                    {
                        Log("Selected " + searchResultsDecision.SelectedName, MediaScoutMessage.MessageType.Task);
                    }
                }
            }

            return searchResultsDecision;
        }

        // The match an ID tag in the names points at, confirmed with the site, or null to search as usual. A movie's TMDB ID is used
        // directly, and its IMDb ID is looked up with TMDB's /find. A show's TheTVDB ID is used directly; its IMDb or TMDB ID is looked
        // up through TheTVDB's remote-ID search. A looked-up ID is used only when exactly one movie or show has it.
        private async Task<(string Id, string? Name)?> IdFromNameTagsAsync(bool isMovie, string?[] names, CancellationToken cancellationToken)
        {
            IReadOnlyList<ProviderId> tags = ProviderIdTags.Find(names);
            if (tags.Count == 0)
            {
                return null;
            }

            try
            {
                if (isMovie)
                {
                    if (tags.FirstOrDefault(tag => tag.Source == "tmdb") is { } tmdb && int.TryParse(tmdb.Value, NumberStyles.None, CultureInfo.InvariantCulture, out int movieId))
                    {
                        var found = await _tmdbService.GetMovieByIdAsync(movieId, LanguageHelper.GetLanguageAbbreviation(), cancellationToken);
                        Log($"Using the TMDB ID {movieId} from the name ({found.Title})", MediaScoutMessage.MessageType.Task);
                        return (movieId.ToString(CultureInfo.InvariantCulture), found.Title);
                    }

                    // An IMDb ID is looked up with TMDB's /find, and used only when exactly one movie has it.
                    if (tags.FirstOrDefault(tag => tag.Source == "imdb") is { } imdb)
                    {
                        var found = await _tmdbService.FindByExternalIdAsync(imdb.Value, "imdb_id", LanguageHelper.GetLanguageAbbreviation(), cancellationToken);
                        if (found.MovieResults.Count == 1)
                        {
                            var match = found.MovieResults[0];
                            Log($"Using the IMDb ID {imdb.Value} from the name ({match.Title})", MediaScoutMessage.MessageType.Task);
                            return (match.Id.ToString(CultureInfo.InvariantCulture), match.Title);
                        }
                    }

                    Log("The ID in the name matched no single movie; searching by title", MediaScoutMessage.MessageType.Warning);
                    return null;
                }

                if (tags.FirstOrDefault(tag => tag.Source == "tvdb") is { } tvdb && long.TryParse(tvdb.Value, NumberStyles.None, CultureInfo.InvariantCulture, out long seriesId))
                {
                    var series = await _tvdbService.GetSeriesByIdAsync(seriesId, cancellationToken);
                    Log($"Using the TheTVDB ID {seriesId} from the name ({series.Name})", MediaScoutMessage.MessageType.Task);
                    return (seriesId.ToString(CultureInfo.InvariantCulture), series.Name);
                }

                foreach (ProviderId remote in tags.Where(tag => tag.Source is "imdb" or "tmdb").OrderBy(tag => tag.Source == "imdb" ? 0 : 1))
                {
                    var shows = (await _tvdbService.GetSearchResultsByRemoteIdAsync(remote.Value, cancellationToken))
                        .Where(result => result.Series != null).Select(result => result.Series!).DistinctBy(show => show.Id).ToList();
                    if (shows.Count == 1)
                    {
                        Log($"Using the {(remote.Source == "imdb" ? "IMDb" : "TMDB")} ID {remote.Value} from the name ({shows[0].Name})", MediaScoutMessage.MessageType.Task);
                        return (shows[0].Id.ToString(CultureInfo.InvariantCulture), shows[0].Name);
                    }
                }
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                Log("The ID in the name could not be looked up (" + ex.Message + "); searching by title", MediaScoutMessage.MessageType.Warning);
                return null;
            }

            Log("The ID in the name matched no single show; searching by title", MediaScoutMessage.MessageType.Warning);
            return null;
        }

        public async Task<TVShowXML> GetTvShowXmlAsync(string seriesId, string? searchTerm = null, CancellationToken cancellationToken = default)
        {
            long id = long.Parse(seriesId);
            string tvdbLanguage = await LanguageHelper.ResolveTvdbLanguageCodeAsync(_tvdbService, LanguageHelper.GetLanguageAbbreviation(), cancellationToken);

            MediaScout.MetadataService.TVDB.v4.Model.SeriesExtended series;
            try
            {
                series = await _tvdbService.GetSeriesExtendedByIdAsync(id, includeTranslations: true, cancellationToken: cancellationToken);
            }
            catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                // TVDB's search index can list a series that its own primary database never actually
                // published (confirmed live: "1776: American Independence" -> tvdb_id 482214, 404 on
                // the extended endpoint) - a TVDB data gap, not a MediaScout bug.
                throw new InvalidOperationException(
                    $"TVDB has no data for \"{searchTerm ?? seriesId}\" (ID {id}) - a gap in TVDB's database.", ex);
            }

            var seriesEpisodes = await _tvdbService.GetLocalizedSeriesEpisodesAsync(seriesId, tvdbLanguage: tvdbLanguage, cancellationToken: cancellationToken);
            var seriesTranslation = await _tvdbService.GetSeriesTranslationOrDefaultAsync(series, tvdbLanguage, cancellationToken);

            TVShowXML tvShowXML = series.ToTvShowXml(seriesTranslation, tvdbLanguage);
            tvShowXML.Seasons = seriesEpisodes.ToSeasons(tvShowXML.ID!);
            await _tvdbService.ApplySeasonTextAsync(tvShowXML, series, tvdbLanguage, warning => Log(warning, MediaScoutMessage.MessageType.Warning), cancellationToken);
            await ApplyTmdbRatingAsync(tvShowXML, series, cancellationToken);
            await ApplyTmdbCrewAsync(tvShowXML, series, cancellationToken);
            return tvShowXML;
        }

        // RemoteIds - the same cross-reference TVDB already returns and this codebase already uses
        // for IMDBID/Zap2ItID.
        private async Task ApplyTmdbRatingAsync(TVShowXML tvShowXML, MediaScout.MetadataService.TVDB.v4.Model.SeriesExtended series, CancellationToken cancellationToken)
        {
            _context = new TranscriptContext(TranscriptMediaType.TVShow, tvShowXML.SeriesName ?? tvShowXML.Title);

            string? tmdbId = series.GetTmdbId();
            if (string.IsNullOrEmpty(tmdbId) || !int.TryParse(tmdbId, out int id))
            {
                return;
            }

            try
            {
                var tmdbShow = await _tmdbService.GetTVShowByIdAsync(id, LanguageHelper.GetLanguageAbbreviation(), cancellationToken);
                tvShowXML.Rating = tmdbShow.VoteAverage.ToString(CultureInfo.InvariantCulture);
                tvShowXML.RatingCount = tmdbShow.VoteCount.ToString(CultureInfo.InvariantCulture);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                // TVDB's TheMovieDB.com cross-reference can be stale/incorrect, so a failed TMDB
                // lookup here shouldn't fail the whole TV show fetch - just leave the rating unset.
                Log(String.Format("Unable to Fetch TMDB Rating: {0}", ex.Message), MediaScoutMessage.MessageType.Warning);
            }
        }

        // RemoteIds - the same TVDB->TMDB cross-reference ApplyTmdbRatingAsync uses. TVDB has no
        // series-level crew data (confirmed live: SeriesExtended.Characters is always PeopleType
        // "Actor"), so Crew comes entirely from TMDB's /tv/{id}/aggregate_credits, which aggregates
        // Director/Writer/etc. across the whole show server-side. A failed cross-reference or lookup
        // here just leaves Crew empty, same as a failed rating lookup leaves the rating unset.
        private async Task ApplyTmdbCrewAsync(TVShowXML tvShowXML, MediaScout.MetadataService.TVDB.v4.Model.SeriesExtended series, CancellationToken cancellationToken)
        {
            _context = new TranscriptContext(TranscriptMediaType.TVShow, tvShowXML.SeriesName ?? tvShowXML.Title);

            string? tmdbId = series.GetTmdbId();
            if (string.IsNullOrEmpty(tmdbId) || !int.TryParse(tmdbId, out int id))
            {
                return;
            }

            try
            {
                var credits = await _tmdbService.GetTvAggregateCreditsAsync(id, LanguageHelper.GetLanguageAbbreviation(), cancellationToken);
                tvShowXML.Persons.AddRange(credits.ToCrewPersonList());
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                Log(String.Format("Unable to Fetch TMDB Crew: {0}", ex.Message), MediaScoutMessage.MessageType.Warning);
            }
        }

        public async Task<MovieXML> GetMovieXmlAsync(string movieId, CancellationToken cancellationToken = default)
        {
            int id = int.Parse(movieId);
            string language = LanguageHelper.GetLanguageAbbreviation();
            var movie = await _tmdbService.GetMovieByIdAsync(id, language, cancellationToken);
            var credits = await _tmdbService.GetMovieCreditsAsync(id, language, cancellationToken);
            return movie.ToMovieXml(credits);
        }

        public async Task<EpisodeXML?> GetEpisodeXmlAsync(string seriesId, int seasonNumber, int episodeNumber, CancellationToken cancellationToken = default)
        {
            string tvdbLanguage = await LanguageHelper.ResolveTvdbLanguageCodeAsync(_tvdbService, LanguageHelper.GetLanguageAbbreviation(), cancellationToken);
            var seriesEpisodes = await _tvdbService.GetLocalizedSeriesEpisodesAsync(seriesId, tvdbLanguage: tvdbLanguage, cancellationToken: cancellationToken);
            var episode = seriesEpisodes.Episodes?.FirstOrDefault(ep => ep.SeasonNumber == seasonNumber && ep.Number == episodeNumber);
            return episode?.ToEpisodeXml(seriesId);
        }

        // A failed search (TMDB/TVDB down, an unexpectedly-shaped result, etc.) is treated the same
        // as "no results" rather than left to propagate uncaught - both the caller in SearchForIdAsync
        // and the retry loop in PromptForSearchTermAsync already fall back to prompting the user for
        // a search term when Results comes back empty, which is exactly the recoverable behavior
        // this should have instead of aborting the whole Process operation.
        private async Task<object[]> SearchMoviesAsync(string? searchTerm, string? searchYear, CancellationToken cancellationToken)
        {
            try
            {
                string language = LanguageHelper.GetLanguageAbbreviation();

                // TMDB's year is a hard filter (it matches any release date, regional ones included), so a wrong year returns other
                // films and hides the one wanted. Search with it first, and use that only when something in it is called what was
                // searched for; otherwise search again without it, as if no year had been given.
                string? year = NormalizeSearchYear(searchYear);
                if (year != null && !string.IsNullOrWhiteSpace(searchTerm))
                {
                    var withYear = await _tmdbService.SearchMovieAsync(searchTerm, int.Parse(year, CultureInfo.InvariantCulture), language, cancellationToken: cancellationToken);
                    if (withYear.Results.Any(movie => SearchTitleMatch.AnyIsNamed([movie.Title, movie.OriginalTitle], searchTerm)))
                    {
                        return withYear.ToMovieXmlArray();
                    }

                    Log($"No movie called \"{searchTerm}\" released in {year}; searched without the year.", MediaScoutMessage.MessageType.Warning);
                }

                var page = await _tmdbService.SearchMovieAsync(searchTerm!, null, language, cancellationToken: cancellationToken);
                return page.ToMovieXmlArray();
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                Log("Movie search failed: " + ex.Message, MediaScoutMessage.MessageType.Error);
                return Array.Empty<object>();
            }
        }

        // TVDB answers a search with only its first 50 results unless asked for more, and lists titles that equal the query
        // first. A series indexed under its native name sits further down: "The Bridge" has 167 results and Bron (2011)
        // is the 118th, so the default 50 never showed it. 200 covers that with room to spare; the response stays under
        // about 1.5 MB even for a one-word query like "The".
        public const int TvSearchResultLimit = 200;

        // A year worth sending to TVDB or TMDB is four digits; anything else typed in the box is ignored rather than failing the search.
        public static string? NormalizeSearchYear(string? searchYear)
        {
            string? year = searchYear?.Trim();
            return year is { Length: 4 } && int.TryParse(year, NumberStyles.None, CultureInfo.InvariantCulture, out _) ? year : null;
        }

        private async Task<object[]> SearchTVShowsAsync(string? searchTerm, string? searchYear, CancellationToken cancellationToken)
        {
            try
            {
                // TVDB's year is a hard filter, so a wrong year would hide the show. Search with it first, and use that only when
                // something in it actually matches the term; otherwise search again without it, as if no year had been given.
                string? tvdbLanguage = null;
                string? year = NormalizeSearchYear(searchYear);
                if (year != null && !string.IsNullOrWhiteSpace(searchTerm))
                {
                    var yearResults = await _tvdbService.SearchAsync(searchTerm, "series", TvSearchResultLimit, year, cancellationToken);
                    tvdbLanguage = await LanguageHelper.ResolveTvdbLanguageCodeAsync(_tvdbService, LanguageHelper.GetLanguageAbbreviation(), cancellationToken);
                    TVShowXML[] withYear = yearResults.ToTvShowXmlArray(tvdbLanguage);
                    if (withYear.Any(show => SearchTitleMatch.AnyIsNamed([show.Title, .. show.Aliases], searchTerm)))
                    {
                        return withYear;
                    }

                    Log($"No TV show matching \"{searchTerm}\" first aired in {year}; searched without the year.", MediaScoutMessage.MessageType.Warning);
                }

                var results = await _tvdbService.SearchAsync(searchTerm, "series", TvSearchResultLimit, cancellationToken);
                tvdbLanguage ??= await LanguageHelper.ResolveTvdbLanguageCodeAsync(_tvdbService, LanguageHelper.GetLanguageAbbreviation(), cancellationToken);
                return results.ToTvShowXmlArray(tvdbLanguage);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                Log("TV show search failed: " + ex.Message, MediaScoutMessage.MessageType.Error);
                return Array.Empty<object>();
            }
        }

        // Bypasses free-text search entirely for a known TVDB series - either its numeric ID or its
        // slug (e.g. "bron-broen") - for cases where search can't reliably surface the right series
        // (e.g. it's indexed under a native title different from what the user knows it as). Routes
        // through GetSeriesExtendedByIdAsync (rather than the bare GetSeriesByIdAsync/GetSeriesBySlugAsync,
        // whose Series DTO has no Overview at all and only a single unranked default poster) so the
        // search preview already carries the same language-correct title/overview/ranked-artwork the
        // details screen will show once selected.
        private async Task<object[]> SearchTVShowsByIdOrSlugAsync(string idOrSlug, CancellationToken cancellationToken)
        {
            try
            {
                long tvdbId;
                if (!long.TryParse(idOrSlug, out tvdbId))
                {
                    var seriesBySlug = await _tvdbService.GetSeriesBySlugAsync(idOrSlug.Trim(), cancellationToken);
                    if (seriesBySlug == null)
                    {
                        return Array.Empty<object>();
                    }
                    tvdbId = seriesBySlug.Id;
                }

                string tvdbLanguage = await LanguageHelper.ResolveTvdbLanguageCodeAsync(_tvdbService, LanguageHelper.GetLanguageAbbreviation(), cancellationToken);
                var seriesExtended = await _tvdbService.GetSeriesExtendedByIdAsync(tvdbId, includeTranslations: true, cancellationToken: cancellationToken);
                var seriesTranslation = await _tvdbService.GetSeriesTranslationOrDefaultAsync(seriesExtended, tvdbLanguage, cancellationToken);

                return new object[] { seriesExtended.ToTvShowXml(seriesTranslation, tvdbLanguage) };
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                return Array.Empty<object>();
            }
        }

        // Bypasses free-text search entirely for a known TMDB movie ID.
        private async Task<object[]> SearchMoviesByIdAsync(string id, CancellationToken cancellationToken)
        {
            if (!int.TryParse(id, out int tmdbId))
            {
                return Array.Empty<object>();
            }

            try
            {
                var movie = await _tmdbService.GetMovieByIdAsync(tmdbId, LanguageHelper.GetLanguageAbbreviation(), cancellationToken);
                return movie.ToMovieXmlArray();
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                return Array.Empty<object>();
            }
        }

        // The year and ID of what is being searched for, already known from its saved metadata or folder name, to fill in the search
        // dialog with. Only the dialog uses them: the user sees them and can clear them before searching. SearchForIdAsync has
        // loaded the item already, so its Year is the saved one when there is one (GetYearFromFolder returns that first).
        private static string? KnownYear(object item, bool isMovie) => isMovie ? (item as Movie)?.GetYearFromFolder() : (item as TVShow)?.GetYearFromFolder();

        private static string? KnownId(object item, bool isMovie) => isMovie ? (item as Movie)?.ID : (item as TVShow)?.ID;

        private async Task<SearchResultsDecision> PromptForSearchTermAsync(string searchObjectName, string? searchTerm, string? searchYear, string? idOrSlug, bool isMovie, bool forced, bool canUserSkip, CancellationToken cancellationToken)
        {
            SearchResultsDecision searchResultsDecision = new();

            while ((searchResultsDecision.Results == null || searchResultsDecision.Results.Length == 0) && (searchResultsDecision.Decision == DecisionType.Continue))
            {
                var promptResult = _dialogService.ShowSearchTermPrompt(searchObjectName, searchTerm, searchYear, forced, canUserSkip, isMovie, idOrSlug);
                searchTerm = promptResult.Term;
                searchYear = promptResult.Year;
                searchResultsDecision.Decision = promptResult.Decision;
                if (searchResultsDecision.Decision == DecisionType.Continue)
                {
                    // What was typed (an empty box included) is shown again if this search finds nothing.
                    idOrSlug = promptResult.IdOrSlug ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(idOrSlug))
                    {
                        searchResultsDecision.Results = isMovie
                           ? await SearchMoviesByIdAsync(idOrSlug, cancellationToken)
                           : await SearchTVShowsByIdOrSlugAsync(idOrSlug, cancellationToken);
                    }
                    else if (isMovie)
                    {
                        searchResultsDecision.Results = await SearchMoviesAsync(searchTerm, searchYear, cancellationToken);
                    }
                    else
                    {
                        searchResultsDecision.Results = await SearchTVShowsAsync(searchTerm, searchYear, cancellationToken);
                    }
                }
            }

            searchResultsDecision.SearchTerm = searchTerm;
            searchResultsDecision.SearchYear = searchYear;
            searchResultsDecision.SearchIdOrSlug = idOrSlug;

            return searchResultsDecision;
        }

        private async Task<SearchResultsDecision> PromptForSelectionAsync(string searchObjectName, SearchResultsDecision searchResultsDecision, object item, bool isMovie, bool skip, CancellationToken cancellationToken)
        {
            var selectionResult = _dialogService.ShowSearchResultSelection(searchObjectName, searchResultsDecision.Results, isMovie, skip);
            searchResultsDecision.Decision = selectionResult.Decision;
            if (searchResultsDecision.Decision == DecisionType.SearchAgain)
            {
                searchResultsDecision = await PromptForSearchTermAsync(searchObjectName, searchResultsDecision.SearchTerm, searchResultsDecision.SearchYear ?? KnownYear(item, isMovie), searchResultsDecision.SearchIdOrSlug ?? KnownId(item, isMovie), isMovie, true, skip, cancellationToken);
                if (searchResultsDecision.Results != null)
                {
                    if (searchResultsDecision.Results.Length == 0)
                    {
                        searchResultsDecision = await PromptForSearchTermAsync(searchObjectName, searchResultsDecision.SearchTerm, searchResultsDecision.SearchYear, searchResultsDecision.SearchIdOrSlug, isMovie, false, skip, cancellationToken);
                    }

                    if (searchResultsDecision.Decision == DecisionType.Continue)
                    {
                        if (Properties.Settings.Default.SilentMode)
                        {
                            if (isMovie)
                            {
                                SearchResultRanker.SetBestMatchOnTopInMovieResults(searchResultsDecision.Results, item as Movie, searchResultsDecision.SearchTerm);
                            }
                            else
                            {
                                SearchResultRanker.SetBestMatchOnTopInTVShowResults(searchResultsDecision.Results, item as TVShow, searchResultsDecision.SearchTerm);
                            }
                            searchResultsDecision = GetSelectedIDAndName(searchResultsDecision, isMovie, 0);
                        }
                        else
                        {
                            if (isMovie)
                            {
                                SearchResultRanker.SetBestMatchOnTopInMovieResults(searchResultsDecision.Results, item as Movie, searchResultsDecision.SearchTerm);
                            }
                            else
                            {
                                SearchResultRanker.SetBestMatchOnTopInTVShowResults(searchResultsDecision.Results, item as TVShow, searchResultsDecision.SearchTerm);
                            }
                            searchResultsDecision = await PromptForSelectionAsync(searchObjectName, searchResultsDecision, item, isMovie, skip, cancellationToken);
                        }
                    }
                }
            }

            if (selectionResult.Decision == DecisionType.Continue)
            {
                if (isMovie)
                {
                    MovieXML? movieXML = selectionResult.Selected as MovieXML;
                    searchResultsDecision.SelectedName = movieXML!.Title;
                    searchResultsDecision.SelectedID = movieXML.ID;
                }
                else
                {
                    TVShowXML? tvShowXML = selectionResult.Selected as TVShowXML;
                    searchResultsDecision.SelectedName = tvShowXML!.Title;
                    searchResultsDecision.SelectedID = tvShowXML.ID;
                }
            }

            return searchResultsDecision;
        }

        private SearchResultsDecision GetSelectedIDAndName(SearchResultsDecision searchResultsDecision, bool isMovie, int index)
        {
            MovieXML? movieXML;
            TVShowXML? tvShowXML;
            if (isMovie)
            {
                movieXML = searchResultsDecision.Results![index] as MovieXML;
                searchResultsDecision.SelectedName = movieXML!.Title;
                searchResultsDecision.SelectedID = movieXML.ID;
            }
            else
            {
                tvShowXML = searchResultsDecision.Results![index] as TVShowXML;
                searchResultsDecision.SelectedName = tvShowXML!.Title;
                searchResultsDecision.SelectedID = tvShowXML.ID;
            }
            return searchResultsDecision;
        }
    }
}
