using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediaScout.MetadataService.TVDB.v4;
using MediaScout.MetadataService.TVDB.v4.Model;
using MediaScout.Helpers;
using MediaScout.Models.XML;

namespace MediaScout.MetadataMapping
{
    /// <summary>
    /// Maps MediaScout.MetadataService.TVDB (v4) raw TVDB API DTOs onto the existing
    /// TVShowXML/EpisodeXML/PersonXML/PosterXML models (MediaScout.Models.XML)
    /// so the existing NFO-writing extensions (TVShowXMLExtensions.SaveNFO, etc.) keep working
    /// unchanged.
    /// </summary>
    public static class TvdbMappingExtensions
    {
        // TVDB v4's artwork "type" ids are fixed, documented constants (confirmed live via
        // GetArtworkTypesAsync against the real API): 1=series Banner, 2=series Poster,
        // 3=series Background, 6=season Banner, 7=season Poster, 8=season Background.
        private const int SeriesBannerArtworkType = 1;
        private const int SeriesPosterArtworkType = 2;
        private const int SeriesBackgroundArtworkType = 3;
        private const int SeasonBannerArtworkType = 6;
        private const int SeasonPosterArtworkType = 7;
        private const int SeasonBackgroundArtworkType = 8;

        // TVDB's own default/fallback language for untranslated data - matches the "eng" literal
        // default already used throughout MediaScout.MetadataService.TVDB's translation endpoints.
        public const string TvdbDefaultLanguage = "eng";

        /// <summary>
        /// Fetches series episodes in the requested TVDB language via TVDB's per-language endpoint,
        /// which already returns each episode's translation-or-fallback-to-original Name/Overview in
        /// one response - including for "eng", since the un-suffixed episode endpoint returns the
        /// show's ORIGINAL language, not English (the same gotcha as GetSeriesTranslationOrDefaultAsync
        /// below), so "eng" must never be special-cased into skipping this call.
        /// </summary>
        public static Task<SeriesEpisodes> GetLocalizedSeriesEpisodesAsync(this ITVDBMetadataService tvdbService, string tvdbId, string seasonType = "default", string tvdbLanguage = TvdbDefaultLanguage, bool forceRefresh = false, CancellationToken cancellationToken = default) =>
           tvdbService.GetAllSeriesEpisodesByIdAndLanguageAsync(tvdbId, seasonType, string.IsNullOrEmpty(tvdbLanguage) ? TvdbDefaultLanguage : tvdbLanguage, forceRefresh, cancellationToken);

        /// <summary>
        /// Resolves a series' title/overview translation for the requested language, or null when
        /// none exists (TVDB returns a 404 for a live lookup in that case) - callers should treat null
        /// as "use the series' own text unchanged", exactly like a failed TMDB rating lookup leaves the
        /// rating unset. Never special-cases "eng": the un-suffixed /v4/series/{id}/extended endpoint
        /// returns the series' ORIGINAL/PRIMARY language (e.g. Swedish for Bron), not English, so an
        /// English-locale user needs this lookup exactly like every other language.
        /// Prefers translations already bundled on <paramref name="series"/> (populated only when it
        /// was fetched with includeTranslations: true, i.e. TVDB's meta=translations) - no extra HTTP
        /// call needed in that case - falling back to a live per-language lookup otherwise.
        /// </summary>
        public static async Task<Translation?> GetSeriesTranslationOrDefaultAsync(this ITVDBMetadataService tvdbService, SeriesExtended series, string? tvdbLanguage, CancellationToken cancellationToken = default)
        {
            if (series == null || string.IsNullOrEmpty(tvdbLanguage))
            {
                return null;
            }

            var bundled = series.GetBundledTranslationOrDefault(tvdbLanguage);
            if (bundled != null)
            {
                return bundled;
            }

            try
            {
                return await tvdbService.GetSeriesTranslationByIdAndLanguageAsync(series.Id, tvdbLanguage, cancellationToken);
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                return null;
            }
        }

        // TranslationExtended carries name/overview translations as two separate lists (a series can
        // have a name translation without an overview translation, or vice versa) - merge whichever
        // pieces exist for the requested language into one Translation, so callers only need one null
        // check, exactly like the live GetSeriesTranslationByIdAndLanguageAsync response shape.
        private static Translation? GetBundledTranslationOrDefault(this SeriesExtended series, string tvdbLanguage)
        {
            var nameTranslation = series.Translations?.NameTranslations?
               .FirstOrDefault(t => string.Equals(t.Language, tvdbLanguage, StringComparison.OrdinalIgnoreCase));
            var overviewTranslation = series.Translations?.OverviewTranslations?
               .FirstOrDefault(t => string.Equals(t.Language, tvdbLanguage, StringComparison.OrdinalIgnoreCase));

            if (nameTranslation == null && overviewTranslation == null)
            {
                return null;
            }

            return new Translation
            {
                Language = tvdbLanguage,
                Name = nameTranslation?.Name,
                Overview = overviewTranslation?.Overview,
            };
        }

        public static TVShowXML ToTvShowXml(this SeriesExtended series, Translation? translation = null, string? preferredTvdbLanguage = null)
        {
            TVShowXML tvShowXML = new()
            {
                ID = series.Id.ToString(CultureInfo.InvariantCulture),
                SeriesName = !string.IsNullOrEmpty(translation?.Name) ? translation.Name : series.Name,
                Overview = !string.IsNullOrEmpty(translation?.Overview) ? translation.Overview : series.Overview,
                Status = series.Status?.Name,
                FirstAired = series.FirstAired,
                Network = series.OriginalNetwork?.Name ?? series.LatestNetwork?.Name,
                Year = series.Year,
            };

            tvShowXML.AlternativeTitles = BuildAlternativeTitles(series, tvShowXML.SeriesName);

            if (series.Genres != null)
            {
                tvShowXML.Genre = ListHelper.BuildStringFromGenreEnumerable(series.Genres.Select(g => new GenreXML { Name = g.Name }));
            }

            if (series.RemoteIds != null)
            {
                tvShowXML.IMDBID = series.RemoteIds.FirstOrDefault(r => r.SourceName?.IndexOf("IMDB", StringComparison.OrdinalIgnoreCase) >= 0)?.Id;
                tvShowXML.Zap2ItID = series.RemoteIds.FirstOrDefault(r => r.SourceName?.IndexOf("Zap2it", StringComparison.OrdinalIgnoreCase) >= 0)?.Id;
            }

            if (series.Artworks != null)
            {
                tvShowXML.PosterThumb = SelectBestArtwork(series.Artworks, SeriesPosterArtworkType, preferredTvdbLanguage)?.Image;
                tvShowXML.FanArtThumb = SelectBestArtwork(series.Artworks, SeriesBackgroundArtworkType, preferredTvdbLanguage)?.Image;
                tvShowXML.BannerThumb = SelectBestArtwork(series.Artworks, SeriesBannerArtworkType, preferredTvdbLanguage)?.Image;
            }

            if (series.Characters != null)
            {
                // SeriesExtended.Characters is TVDB's main-cast roster only - confirmed live against
                // the real API that every entry here has PeopleType "Actor"; Director/Writer/Guest
                // Star credits exist on TVDB but only via the per-episode extended endpoint
                // (EpisodeExtended.Characters), which isn't fetched here. So every series-level
                // entry is mapped as Actor - no PeopleType-based bucketing to attempt.
                foreach (var character in series.Characters)
                {
                    tvShowXML.Persons.Add(new PersonXML
                    {
                        ID = character.Id.ToString(CultureInfo.InvariantCulture),
                        Name = character.PersonName,
                        Type = "Actor",
                        Role = character.Name,
                        Thumb = character.PersonImgURL ?? character.Image,
                    });
                }
            }

            tvShowXML.Actors = ListHelper.BuildStringFromCastEnumerable(tvShowXML.Persons);

            return tvShowXML;
        }

        // Every other name TVDB holds for the series: its own name, the aliases (each tagged with a language) and the translated
        // names. Bron (2011), whose English name is "The Bridge (2011)", comes back as "Bron (2011)", "Broen", "Bron/Broen",
        // "Die Brücke - Transit in den Tod" and so on. The title in use is left out, blanks and repeats (ignoring case) are
        // dropped, and the order is kept: the series' own name first, then aliases, then translations.
        internal static List<string> BuildAlternativeTitles(SeriesExtended series, string? currentTitle)
        {
            IEnumerable<string?> candidates =
                new[] { series.Name }
                .Concat(series.Aliases?.Select(a => a.Name) ?? [])
                .Concat(series.Translations?.NameTranslations?.Select(t => t.Name) ?? [])
                .Concat(series.Translations?.Alias ?? []);

            string? current = currentTitle?.Trim();
            return candidates
                .Select(c => c?.Trim())
                .Where(name => !string.IsNullOrEmpty(name))
                .Select(name => name!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(name => !string.Equals(name, current, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        public static string? GetTmdbId(this SeriesExtended series) =>
            series.RemoteIds?.FirstOrDefault(r => r.SourceName?.IndexOf("TheMovieDB", StringComparison.OrdinalIgnoreCase) >= 0)?.Id;

        public static TVShowXML[] ToTvShowXmlArray(this IEnumerable<SearchResult> searchResults, string? preferredTvdbLanguage = null)
        {
            return searchResults
               .Where(r => string.Equals(r.Type, "series", StringComparison.OrdinalIgnoreCase))
               .Select(r => new TVShowXML
               {
                   ID = r.TvdbId,
                   SeriesName = ResolveTranslatedText(r.Translations, preferredTvdbLanguage) ?? r.Name,
                   Overview = ResolveTranslatedText(r.Overviews, preferredTvdbLanguage) ?? r.Overview,
                   Year = r.Year,
                   PosterThumb = r.ImageUrl ?? r.Poster,
                   Aliases = BuildAliasSet(r),
               }).ToArray();
        }

        // SearchResult.Translations/Overviews are bundled in the same /v4/search response - no extra
        // request needed to localize a search result. Keyed by TVDB's own 3-letter language code (e.g.
        // "eng"), matching LanguageHelper.ResolveTvdbLanguageCodeAsync's output - confirmed live against
        // the real /v4/search response for Bron (see TVDBv4SmokeTests.SearchAsync_ForBron_BundlesEnglishNameAndOverviewTranslations).
        private static string? ResolveTranslatedText(Dictionary<string, string>? translations, string? preferredTvdbLanguage)
        {
            if (translations == null || string.IsNullOrEmpty(preferredTvdbLanguage))
            {
                return null;
            }

            string match = translations.FirstOrDefault(kv => string.Equals(kv.Key, preferredTvdbLanguage, StringComparison.OrdinalIgnoreCase)).Value;
            return string.IsNullOrWhiteSpace(match) ? null : match;
        }

        // Aggregates every alias-ish field TVDB's search response carries for a result - the raw
        // Aliases array, the translated display name, and any per-language translations - so a
        // series indexed under its native title (e.g. "Bron/Broen") can still be matched by a
        // search for its English alias ("The Bridge") in TVShowMatchRanker.
        private static string[] BuildAliasSet(SearchResult r)
        {
            var names = new List<string>();

            if (r.Aliases != null)
            {
                names.AddRange(r.Aliases);
            }

            if (!string.IsNullOrWhiteSpace(r.NameTranslated))
            {
                names.Add(r.NameTranslated);
            }

            if (r.Translations != null)
            {
                names.AddRange(r.Translations.Values);
            }

            return names
               .Where(n => !string.IsNullOrWhiteSpace(n))
               .Distinct(StringComparer.OrdinalIgnoreCase)
               .ToArray();
        }

        public static EpisodeXML ToEpisodeXml(this Episode episode, string seriesId)
        {
            return new EpisodeXML
            {
                ID = episode.Id.ToString(CultureInfo.InvariantCulture),
                EpisodeName = episode.Name,
                EpisodeNumber = episode.Number.ToString(CultureInfo.InvariantCulture),
                SeasonNumber = episode.SeasonNumber.ToString(CultureInfo.InvariantCulture),
                SeriesID = seriesId,
                FirstAired = episode.Aired,
                Overview = episode.Overview,
                PosterUrl = episode.Image,
            };
        }

        /// <summary>
        /// Applies a season's TVDB title/overview to <paramref name="season"/>. A title that is empty or
        /// just TVDB's generic "Season N" / "Specials" placeholder is dropped, so unnamed seasons write
        /// nothing and the app falls back to the folder name. Translation text wins when non-empty,
        /// as for the series itself.
        /// </summary>
        public static void ApplySeasonText(this SeasonXML season, string? name, string? overview, Translation? translation = null)
        {
            string? title = !string.IsNullOrWhiteSpace(translation?.Name) ? translation.Name : name;
            season.Name = IsGenericSeasonName(title, season.ID) ? null : title!.Trim();

            string? plot = !string.IsNullOrWhiteSpace(translation?.Overview) ? translation.Overview : overview;
            season.Overview = string.IsNullOrWhiteSpace(plot) ? null : plot.Trim();
        }

        // On a season inside a series-extended response TVDB sends each language list as ONE comma-joined
        // string inside the array (["eng,fra,swe"]), not one code per element, so every entry is split
        // before matching. Plain one-code-per-element lists (["eng","fra"]) work through the same path.
        private static bool HasLanguage(IEnumerable<string>? languages, string language) =>
            languages != null
            && languages
                .SelectMany(entry => entry.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .Contains(language, StringComparer.OrdinalIgnoreCase);

        private static bool IsGenericSeasonName(string? name, int seasonNumber)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return true;
            }

            string trimmed = name.Trim();
            return string.Equals(trimmed, $"Season {seasonNumber}", StringComparison.OrdinalIgnoreCase)
                || (seasonNumber == 0 && string.Equals(trimmed, "Specials", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Fills in each of <paramref name="tvShowXML"/>'s seasons' title/overview from TVDB. Shared by every
        /// place that builds a show (the search-and-select path and a mid-run refresh) so they cannot drift
        /// apart. Best-effort: a missing or failing lookup leaves that season untitled and never throws, like
        /// the TMDB rating/crew lookups. The per-season translation call is only made when TVDB says a
        /// translation exists in <paramref name="tvdbLanguage"/>; otherwise the season's own name from the
        /// series-extended response is used.
        /// </summary>
        public static async Task ApplySeasonTextAsync(this ITVDBMetadataService tvdbService, TVShowXML tvShowXML, SeriesExtended series, string? tvdbLanguage, Action<string>? onWarning = null, CancellationToken cancellationToken = default)
        {
            if (series.Seasons == null)
            {
                return;
            }

            foreach (var season in tvShowXML.Seasons.Values)
            {
                // TVDB lists the same season number once per ordering (official, DVD, absolute...).
                var candidates = series.Seasons.Where(s => s.Number == season.ID).ToList();
                var tvdbSeason = candidates.FirstOrDefault(s => string.Equals(s.Type?.Type, "official", StringComparison.OrdinalIgnoreCase))
                    ?? candidates.FirstOrDefault();
                if (tvdbSeason == null)
                {
                    continue;
                }

                Translation? translation = null;
                bool hasTranslation = !string.IsNullOrEmpty(tvdbLanguage)
                    && (HasLanguage(tvdbSeason.NameTranslations, tvdbLanguage) || HasLanguage(tvdbSeason.OverviewTranslations, tvdbLanguage));
                if (hasTranslation)
                {
                    try
                    {
                        translation = await tvdbService.GetSeasonTranslationByIdAndLanguageAsync(tvdbSeason.Id, tvdbLanguage!, cancellationToken);
                    }
                    catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                    {
                        onWarning?.Invoke(string.Format(CultureInfo.InvariantCulture, "Could not fetch season {0} title: {1}", season.ID, ex.Message));
                    }
                }

                season.ApplySeasonText(tvdbSeason.Name, null, translation);
            }
        }

        public static SortedList<int, SeasonXML> ToSeasons(this SeriesEpisodes seriesEpisodes, string seriesId)
        {
            SortedList<int, SeasonXML> seasons = [];

            if (seriesEpisodes.Episodes == null)
            {
                return seasons;
            }

            foreach (var episode in seriesEpisodes.Episodes)
            {
                if (!seasons.TryGetValue(episode.SeasonNumber, out SeasonXML? seasonXML))
                {
                    seasonXML = new SeasonXML(episode.SeasonNumber, seriesId);
                    seasons.Add(episode.SeasonNumber, seasonXML);
                }

                seasonXML.Episodes[episode.Number] = episode.ToEpisodeXml(seriesId);
            }

            return seasons;
        }

        public static PosterXML[] ToPosterArray(this IEnumerable<Artwork> artworks, int artworkType, string? preferredTvdbLanguage = null)
        {
            var posterList = artworks
               .Where(a => a.Type == artworkType)
               .OrderByDescending(a => ArtworkLanguageRanker.LanguageRank(a.Language, preferredTvdbLanguage))
               .ThenByDescending(a => a.Score)
               .Select(a => new PosterXML
               {
                   PosterUri = a.Image,
                   ThumbUri = a.Thumbnail ?? a.Image,
                   Resolution = a.Width.HasValue && a.Height.HasValue ? $"{a.Width}x{a.Height}" : null,
                   Language = a.Language,
                   Score = a.Score,
                   IncludesText = a.IncludesText,
               }).ToArray();

            return posterList;
        }

        // Shared by ToTvShowXml's thumb selection so it applies the same language/score ranking as
        // ToPosterArray without duplicating the OrderByDescending/ThenByDescending chain per call.
        private static Artwork? SelectBestArtwork(IEnumerable<Artwork> artworks, int artworkType, string? preferredTvdbLanguage) =>
            artworks
               .Where(a => a.Type == artworkType)
               .OrderByDescending(a => ArtworkLanguageRanker.LanguageRank(a.Language, preferredTvdbLanguage))
               .ThenByDescending(a => a.Score)
               .FirstOrDefault();

        public static PosterXML[]? ToSeriesPosterArray(this SeriesExtended series, string? preferredTvdbLanguage = null) => series.Artworks?.ToPosterArray(SeriesPosterArtworkType, preferredTvdbLanguage);
        public static PosterXML[]? ToSeriesBackdropArray(this SeriesExtended series, string? preferredTvdbLanguage = null) => series.Artworks?.ToPosterArray(SeriesBackgroundArtworkType, preferredTvdbLanguage);
        public static PosterXML[]? ToSeriesBannerArray(this SeriesExtended series, string? preferredTvdbLanguage = null) => series.Artworks?.ToPosterArray(SeriesBannerArtworkType, preferredTvdbLanguage);

        public static PosterXML[]? ToSeasonPosterArray(this SeasonExtended season, string? preferredTvdbLanguage = null) => season.Artwork?.ToPosterArray(SeasonPosterArtworkType, preferredTvdbLanguage);
        public static PosterXML[]? ToSeasonBackdropArray(this SeasonExtended season, string? preferredTvdbLanguage = null) => season.Artwork?.ToPosterArray(SeasonBackgroundArtworkType, preferredTvdbLanguage);
        public static PosterXML[]? ToSeasonBannerArray(this SeasonExtended season, string? preferredTvdbLanguage = null) => season.Artwork?.ToPosterArray(SeasonBannerArtworkType, preferredTvdbLanguage);
    }
}
