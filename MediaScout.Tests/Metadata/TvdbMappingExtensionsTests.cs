using System.Collections.Generic;
using System.Linq;
using MediaScout.MetadataService.TVDB.v4.Model;
using MediaScout.MetadataMapping;
using Xunit;

namespace MediaScout.Tests
{
    public class TvdbMappingExtensionsTests
    {
        // Bron (2011), as TVDB holds it: named in Swedish, English translation "The Bridge (2011)", a spread of aliases.
        private static SeriesExtended Bron() => new()
        {
            Id = 252019,
            Name = "Bron (2011)",
            Aliases =
            [
                new Alias { Language = "fra", Name = "The Bridge-Bron" },
                new Alias { Language = "swe", Name = "Bron/Broen" },
                new Alias { Language = "swe", Name = "Broen" },
                new Alias { Language = "swe", Name = "Bron (2011)" },
                new Alias { Language = "deu", Name = "Die Brücke – Transit in den Tod" },
            ],
            Translations = new TranslationExtended
            {
                NameTranslations =
                [
                    new Translation { Language = "dan", Name = "Broen" },
                    new Translation { Language = "eng", Name = "The Bridge (2011)" },
                    new Translation { Language = "deu", Name = "Die Brücke – Transit in den Tod" },
                    new Translation { Language = "fin", Name = "Silta" },
                    new Translation { Language = "xxx", Name = "  " },
                ],
            },
        };

        [Fact]
        public void ToTvShowXml_ListsTheOtherNamesTheSeriesGoesBy_WithoutTheTitleInUse()
        {
            var tvShowXml = Bron().ToTvShowXml(new Translation { Language = "eng", Name = "The Bridge (2011)" });

            Assert.Equal("The Bridge (2011)", tvShowXml.Title);
            // Series name first, then aliases, then translations; nothing repeated, nothing blank, not the title itself.
            Assert.Equal(
                ["Bron (2011)", "The Bridge-Bron", "Bron/Broen", "Broen", "Die Brücke – Transit in den Tod", "Silta"],
                tvShowXml.AlternativeTitles);
        }

        [Fact]
        public void ToTvShowXml_WithNoOtherNames_HasNoAlternativeTitles()
        {
            var tvShowXml = new SeriesExtended { Id = 1, Name = "Heat" }.ToTvShowXml();

            Assert.Empty(tvShowXml.AlternativeTitles);
        }

        [Fact]
        public void ToTvShowXml_IgnoresCaseAndSurroundingSpaceWhenDroppingRepeats()
        {
            var series = new SeriesExtended
            {
                Id = 1,
                Name = "Heat",
                Aliases = [new Alias { Name = " HEAT " }, new Alias { Name = "Eiskalte Leidenschaft" }, new Alias { Name = "eiskalte leidenschaft" }],
            };

            Assert.Equal(["Eiskalte Leidenschaft"], series.ToTvShowXml().AlternativeTitles);
        }

        [Fact]
        public void ToTvShowXmlArray_AggregatesAliasesNameTranslatedAndTranslations()
        {
            var searchResults = new List<SearchResult>
            {
                new() {
                    Type = "series",
                    TvdbId = "246121",
                    Name = "Bron/Broen",
                    Aliases = new[] { "The Bridge" },
                    NameTranslated = "The Bridge",
                    Translations = new Dictionary<string, string> { ["eng"] = "The Bridge", ["deu"] = "Bron" },
                },
            };

            var results = searchResults.ToTvShowXmlArray();

            var tvShowXML = Assert.Single(results);
            Assert.Contains("The Bridge", tvShowXML.Aliases);
            Assert.Contains("Bron", tvShowXML.Aliases);
            // Deduplicated case-insensitively - "The Bridge" appears in both Aliases and Translations.
            Assert.Equal(2, tvShowXML.Aliases.Count());
        }

        [Fact]
        public void ToTvShowXmlArray_PreferredLanguageMatch_UsesBundledTranslation()
        {
            var searchResults = new List<SearchResult>
            {
                new() {
                    Type = "series",
                    TvdbId = "252019",
                    Name = "Bron",
                    Overview = "Två poliser, en dansk och en svensk...",
                    Translations = new Dictionary<string, string> { ["eng"] = "The Bridge", ["deu"] = "Bron" },
                    Overviews = new Dictionary<string, string> { ["eng"] = "A police procedural..." },
                },
            };

            var results = searchResults.ToTvShowXmlArray(preferredTvdbLanguage: "eng");

            var tvShowXML = Assert.Single(results);
            Assert.Equal("The Bridge", tvShowXML.SeriesName);
            Assert.Equal("A police procedural...", tvShowXML.Overview);
        }

        [Fact]
        public void ToTvShowXmlArray_NoMatchingTranslation_FallsBackToPlainText()
        {
            var searchResults = new List<SearchResult>
            {
                new() {
                    Type = "series",
                    TvdbId = "252019",
                    Name = "Bron",
                    Overview = "Två poliser, en dansk och en svensk...",
                    Translations = new Dictionary<string, string> { ["deu"] = "Bron" },
                },
            };

            var results = searchResults.ToTvShowXmlArray(preferredTvdbLanguage: "eng");

            var tvShowXML = Assert.Single(results);
            Assert.Equal("Bron", tvShowXML.SeriesName);
            Assert.Equal("Två poliser, en dansk och en svensk...", tvShowXML.Overview);
        }

        [Fact]
        public void ToPosterArray_OrdersByPreferredLanguageThenNullThenScore()
        {
            var artworks = new List<Artwork>
            {
                new() { Type = 2, Language = "spa", Score = 100 },
                new() { Type = 2, Language = null, Score = 50 },
                new() { Type = 2, Language = "eng", Score = 10 },
                new() { Type = 2, Language = null, Score = 90 },
            };

            var posters = artworks.ToPosterArray(2, preferredTvdbLanguage: "eng");

            // Preferred language first, then null/textless ordered by score desc, then other languages.
            Assert.Equal("eng", posters[0].Language);
            Assert.Null(posters[1].Language);
            Assert.Equal(90, posters[1].Score);
            Assert.Null(posters[2].Language);
            Assert.Equal(50, posters[2].Score);
            Assert.Equal("spa", posters[3].Language);
        }

        [Fact]
        public void ToTvShowXml_NoTranslation_UsesSeriesNameAndOverview()
        {
            var series = new SeriesExtended { Id = 246121, Name = "Bron/Broen", Overview = "Native overview", Year = "2011" };

            var tvShowXML = series.ToTvShowXml();

            Assert.Equal("246121", tvShowXML.ID);
            Assert.Equal("Bron/Broen", tvShowXML.SeriesName);
            Assert.Equal("Native overview", tvShowXML.Overview);
        }

        [Fact]
        public void ToTvShowXml_WithTranslation_PrefersTranslatedNameAndOverview()
        {
            var series = new SeriesExtended { Id = 246121, Name = "Bron/Broen", Overview = "Native overview" };
            var translation = new Translation { Name = "The Bridge", Overview = "Translated overview" };

            var tvShowXML = series.ToTvShowXml(translation);

            Assert.Equal("The Bridge", tvShowXML.SeriesName);
            Assert.Equal("Translated overview", tvShowXML.Overview);
        }

        [Fact]
        public void ToTvShowXml_FallsBackToLatestNetwork_WhenNoOriginalNetwork()
        {
            var series = new SeriesExtended { Id = 1, Name = "Show", LatestNetwork = new Company { Name = "Latest Co" } };

            var tvShowXML = series.ToTvShowXml();

            Assert.Equal("Latest Co", tvShowXML.Network);
        }

        [Fact]
        public void ToTvShowXml_PrefersOriginalNetworkOverLatestNetwork()
        {
            var series = new SeriesExtended
            {
                Id = 1,
                Name = "Show",
                OriginalNetwork = new Company { Name = "Original Co" },
                LatestNetwork = new Company { Name = "Latest Co" },
            };

            var tvShowXML = series.ToTvShowXml();

            Assert.Equal("Original Co", tvShowXML.Network);
        }

        [Fact]
        public void ToTvShowXml_ExtractsImdbAndZap2ItRemoteIdsCaseInsensitively()
        {
            var series = new SeriesExtended
            {
                Id = 1,
                Name = "Show",
                RemoteIds =
                [
                    new RemoteId { SourceName = "imdb", Id = "tt1234567" },
                    new RemoteId { SourceName = "Zap2it", Id = "SH123456" },
                    new RemoteId { SourceName = "TheMovieDB.com", Id = "999" },
                ],
            };

            var tvShowXML = series.ToTvShowXml();

            Assert.Equal("tt1234567", tvShowXML.IMDBID);
            Assert.Equal("SH123456", tvShowXML.Zap2ItID);
        }

        [Fact]
        public void ToTvShowXml_MapsCharactersAsActors()
        {
            var series = new SeriesExtended
            {
                Id = 1,
                Name = "Show",
                Characters = [new Character { Id = 5, PersonName = "Sofia Helin", Name = "Saga Norén" }],
            };

            var tvShowXML = series.ToTvShowXml();

            var person = Assert.Single(tvShowXML.Persons);
            Assert.Equal("Actor", person.Type);
            Assert.Equal("Sofia Helin", person.Name);
            Assert.Equal("Saga Norén", person.Role);
            Assert.Contains("Sofia Helin", tvShowXML.Actors);
        }

        [Fact]
        public void GetTmdbId_ReturnsIdFromMatchingRemoteId()
        {
            var series = new SeriesExtended
            {
                Id = 1,
                RemoteIds = [new RemoteId { SourceName = "TheMovieDB.com", Id = "603" }],
            };

            Assert.Equal("603", series.GetTmdbId());
        }

        [Fact]
        public void GetTmdbId_ReturnsNull_WhenNoRemoteIds()
        {
            var series = new SeriesExtended { Id = 1, RemoteIds = null };

            Assert.Null(series.GetTmdbId());
        }

        [Fact]
        public void GetTmdbId_ReturnsNull_WhenTmdbNotAmongRemoteIds()
        {
            var series = new SeriesExtended
            {
                Id = 1,
                RemoteIds = [new RemoteId { SourceName = "IMDB", Id = "tt1234567" }],
            };

            Assert.Null(series.GetTmdbId());
        }
    }
}
