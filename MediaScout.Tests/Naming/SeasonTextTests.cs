using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Xml.Serialization;
using MediaScout.Helpers;
using MediaScout.Extensions;
using MediaScout.MetadataMapping;
using MediaScout.MetadataService.TVDB.v4;
using MediaScout.MetadataService.TVDB.v4.Model;
using MediaScout.Models.NFO;
using MediaScout.Models.XML;
using Xunit;

namespace MediaScout.Tests
{
    public class SeasonTextTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "MediaScoutSeasonText_" + Guid.NewGuid().ToString("N"));

        public SeasonTextTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }

        #region ApplySeasonText

        [Fact]
        public void ApplySeasonText_RealTitleAndOverview_AreKept()
        {
            var season = new SeasonXML(2, "1");

            season.ApplySeasonText("Spook Street", "  Lamb faces a threat from the past.  ");

            Assert.Equal("Spook Street", season.Name);
            Assert.Equal("Lamb faces a threat from the past.", season.Overview);
        }

        [Theory]
        [InlineData(1, "Season 1")]
        [InlineData(3, "season 3")]
        [InlineData(0, "Specials")]
        [InlineData(1, "")]
        [InlineData(1, null)]
        [InlineData(1, "   ")]
        public void ApplySeasonText_GenericOrEmptyName_IsDropped(int number, string? name)
        {
            var season = new SeasonXML(number, "1");

            season.ApplySeasonText(name, null);

            Assert.Null(season.Name);
        }

        [Fact]
        public void ApplySeasonText_SpecialsNameOnNumberedSeason_IsKept()
        {
            // "Specials" is only a placeholder for season 0.
            var season = new SeasonXML(4, "1");

            season.ApplySeasonText("Specials", null);

            Assert.Equal("Specials", season.Name);
        }

        [Fact]
        public void ApplySeasonText_TranslationWinsWhenNonEmpty()
        {
            var season = new SeasonXML(1, "1");
            var translation = new Translation { Language = "deu", Name = "Pechvögel", Overview = "Deutsche Zusammenfassung" };

            season.ApplySeasonText("Slow Horses", "English overview", translation);

            Assert.Equal("Pechvögel", season.Name);
            Assert.Equal("Deutsche Zusammenfassung", season.Overview);
        }

        [Fact]
        public void ApplySeasonText_EmptyTranslationFields_FallBackToOriginal()
        {
            var season = new SeasonXML(1, "1");
            var translation = new Translation { Language = "deu", Name = "", Overview = null };

            season.ApplySeasonText("Slow Horses", "English overview", translation);

            Assert.Equal("Slow Horses", season.Name);
            Assert.Equal("English overview", season.Overview);
        }

        [Fact]
        public void ApplySeasonText_ReappliedWithNothing_ClearsPreviousText()
        {
            var season = new SeasonXML(1, "1");
            season.ApplySeasonText("Slow Horses", "Something");

            season.ApplySeasonText(null, null);

            Assert.Null(season.Name);
            Assert.Null(season.Overview);
        }

        #endregion

        #region ApplySeasonTextAsync

        internal class TvdbFake : DispatchProxy
        {
            public Func<long, string, Translation> OnTranslation { get; set; } = (_, _) => throw new InvalidOperationException("unexpected translation call");

            public List<long> TranslationCalls { get; } = [];

            protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
            {
                if (targetMethod!.Name != nameof(ITVDBMetadataService.GetSeasonTranslationByIdAndLanguageAsync))
                {
                    throw new NotImplementedException(targetMethod.Name);
                }

                long id = (long)args![0]!;
                TranslationCalls.Add(id);
                try
                {
                    return Task.FromResult(OnTranslation(id, (string)args[1]!));
                }
                catch (Exception ex)
                {
                    return Task.FromException<Translation>(ex);
                }
            }
        }

        private static (ITVDBMetadataService Service, TvdbFake Fake) CreateTvdb()
        {
            var service = DispatchProxy.Create<ITVDBMetadataService, TvdbFake>();
            return (service, (TvdbFake)(object)service);
        }

        private static TVShowXML ShowWithSeasons(params int[] numbers)
        {
            TVShowXML show = new() { ID = "1", Seasons = [] };
            foreach (int number in numbers)
            {
                show.Seasons[number] = new SeasonXML(number, "1");
            }

            return show;
        }

        private static Season TvdbSeason(long id, int number, string type, string? name, params string[] languages) => new()
        {
            Id = id,
            Number = number,
            Type = new SeasonType { Type = type },
            Name = name,
            // TVDB's real shape for a season: one comma-joined string inside the array.
            NameTranslations = languages.Length == 0 ? [] : [string.Join(",", languages)],
            OverviewTranslations = languages.Length == 0 ? [] : [string.Join(",", languages)],
        };

        [Fact]
        public async Task ApplySeasonTextAsync_UsesOfficialOrdering_AndItsTranslation()
        {
            var (tvdb, fake) = CreateTvdb();
            fake.OnTranslation = (id, lang) => new Translation { Name = "Dead Lions", Overview = "Cold War secrets emerge." };
            var show = ShowWithSeasons(2);
            var series = new SeriesExtended
            {
                Seasons =
                [
                    TvdbSeason(10, 2, "dvd", "DVD Two", "eng"),
                    TvdbSeason(20, 2, "official", "Dead Lions", "eng"),
                    TvdbSeason(30, 2, "absolute", null),
                ],
            };

            await tvdb.ApplySeasonTextAsync(show, series, "eng", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal([20L], fake.TranslationCalls);
            Assert.Equal("Dead Lions", show.Seasons[2].Name);
            Assert.Equal("Cold War secrets emerge.", show.Seasons[2].Overview);
        }

        [Fact]
        public async Task ApplySeasonTextAsync_AlsoAcceptsOneCodePerElementLists()
        {
            var (tvdb, fake) = CreateTvdb();
            fake.OnTranslation = (_, _) => new Translation { Name = "Spook Street", Overview = "A bombing detonates secrets." };
            var show = ShowWithSeasons(4);
            var season = TvdbSeason(40, 4, "official", "Spook Street");
            season.NameTranslations = ["fra", "ENG"];
            season.OverviewTranslations = ["fra", "ENG"];

            await tvdb.ApplySeasonTextAsync(show, new SeriesExtended { Seasons = [season] }, "eng", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal([40L], fake.TranslationCalls);
            Assert.Equal("A bombing detonates secrets.", show.Seasons[4].Overview);
        }

        [Fact]
        public async Task ApplySeasonTextAsync_NoTranslationInLanguage_SkipsTheCallAndUsesTheBaseName()
        {
            var (tvdb, fake) = CreateTvdb();
            var show = ShowWithSeasons(1);
            var series = new SeriesExtended { Seasons = [TvdbSeason(10, 1, "official", "Slow Horses", "fra")] };

            await tvdb.ApplySeasonTextAsync(show, series, "eng", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Empty(fake.TranslationCalls);
            Assert.Equal("Slow Horses", show.Seasons[1].Name);
            Assert.Null(show.Seasons[1].Overview);
        }

        [Fact]
        public async Task ApplySeasonTextAsync_FailingLookup_WarnsAndFallsBackWithoutThrowing()
        {
            var (tvdb, fake) = CreateTvdb();
            fake.OnTranslation = (_, _) => throw new InvalidOperationException("404");
            var show = ShowWithSeasons(1);
            var series = new SeriesExtended { Seasons = [TvdbSeason(10, 1, "official", "Slow Horses", "eng")] };
            var warnings = new List<string>();

            await tvdb.ApplySeasonTextAsync(show, series, "eng", warnings.Add, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Single(warnings);
            Assert.Equal("Slow Horses", show.Seasons[1].Name);
        }

        [Fact]
        public async Task ApplySeasonTextAsync_GenericNamesAndUnknownSeasons_StayUntitled()
        {
            var (tvdb, _) = CreateTvdb();
            var show = ShowWithSeasons(0, 1, 5);
            var series = new SeriesExtended
            {
                Seasons = [TvdbSeason(1, 0, "official", "Specials"), TvdbSeason(2, 1, "official", "Season 1")],
            };

            await tvdb.ApplySeasonTextAsync(show, series, "eng", cancellationToken: TestContext.Current.CancellationToken);

            Assert.All(show.Seasons.Values, s => Assert.Null(s.Name));
        }

        [Fact]
        public async Task ApplySeasonTextAsync_SeriesWithoutSeasons_IsANoOp()
        {
            var (tvdb, fake) = CreateTvdb();
            var show = ShowWithSeasons(1);

            await tvdb.ApplySeasonTextAsync(show, new SeriesExtended { Seasons = null }, "eng", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Empty(fake.TranslationCalls);
            Assert.Null(show.Seasons[1].Name);
        }

        #endregion

        #region tvshow.nfo <namedseason>

        [Fact]
        public void TvShowSaveNfo_WritesNamedSeasons_ForTitledNumberedSeasonsOnly()
        {
            var show = new TVShowXML
            {
                ID = "1",
                SeriesName = "Slow Horses",
                Seasons = new SortedList<int, SeasonXML>
                {
                    [0] = new SeasonXML(0, "1") { Name = "Behind the scenes" },
                    [1] = new SeasonXML(1, "1") { Name = "Slow Horses" },
                    [2] = new SeasonXML(2, "1") { Name = "Spook Street" },
                    [3] = new SeasonXML(3, "1"),
                },
            };

            show.SaveNFO(_dir);

            var nfo = LoadTvShowNfo(show.GetNFOFilePath(_dir));
            Assert.Collection(
                nfo.NamedSeasons,
                s => { Assert.Equal(1, s.Number); Assert.Equal("Slow Horses", s.Name); },
                s => { Assert.Equal(2, s.Number); Assert.Equal("Spook Street", s.Name); });
        }

        [Fact]
        public void TvShowSaveNfo_NoTitledSeasons_OmitsNamedSeasonElementEntirely()
        {
            var show = new TVShowXML
            {
                ID = "1",
                SeriesName = "Plain Show",
                Seasons = new SortedList<int, SeasonXML> { [1] = new SeasonXML(1, "1") },
            };

            show.SaveNFO(_dir);

            Assert.DoesNotContain("namedseason", File.ReadAllText(show.GetNFOFilePath(_dir)));
        }

        [Fact]
        public void TvShowNfo_FromBeforeNamedSeasons_StillLoads()
        {
            string path = Path.Combine(_dir, "tvshow.nfo");
            File.WriteAllText(path, "<?xml version=\"1.0\"?><tvshow><id>5</id><title>Old Show</title></tvshow>");

            var nfo = LoadTvShowNfo(path);

            Assert.Equal("Old Show", nfo.Title);
            Assert.Empty(nfo.NamedSeasons);
        }

        #endregion

        #region season.nfo

        [Fact]
        public void SeasonSaveNfo_RoundTripsTitlePlotAndNumber()
        {
            var season = new SeasonXML(2, "1") { Name = "Spook Street", Overview = "Lamb faces a threat." };

            season.SaveNFO(_dir);

            var loaded = SeasonNFO.TryLoad(TVShowXMLExtensions.GetSeasonNFOFilePath(_dir));
            Assert.NotNull(loaded);
            Assert.Equal("Spook Street", loaded.Title);
            Assert.Equal("Lamb faces a threat.", loaded.Plot);
            Assert.Equal("2", loaded.SeasonNumber);
        }

        [Fact]
        public void SeasonNfo_TryLoad_MissingFile_ReturnsNull()
        {
            Assert.Null(SeasonNFO.TryLoad(Path.Combine(_dir, "season.nfo")));
        }

        [Fact]
        public void SeasonNfo_TryLoad_UnparseableFile_ReturnsNull()
        {
            string path = Path.Combine(_dir, "season.nfo");
            File.WriteAllText(path, "this is not xml <<<");

            Assert.Null(SeasonNFO.TryLoad(path));
        }

        #endregion

        private static TVShowNFO LoadTvShowNfo(string path)
        {
            XmlSerializer serializer = new(typeof(TVShowNFO));
            using StreamReader reader = new(path);
            return (TVShowNFO)serializer.Deserialize(reader)!;
        }

        [Theory]
        [InlineData("Season 04", "Season", 4)]
        [InlineData("The Bridge (2011) - Season 04 (2011)", "Season", 4)]
        [InlineData("The Bridge (2011) - Season 04 (2011) Spook Street", "Season|Seasons", 4)]
        [InlineData("Series 3", "Season|Series", 3)]
        [InlineData("Specials 12", "Season", 12)]
        public void TryGetSeasonNumber_PrefersDigitsAfterKeyword(string folder, string keywords, int expected)
        {
            Assert.Equal(expected, FileSystemHelper.TryGetSeasonNumber(folder, keywords));
        }

        [Fact]
        public void TryGetSeasonNumber_NoDigits_ReturnsNull()
        {
            Assert.Null(FileSystemHelper.TryGetSeasonNumber("Extras", "Season"));
        }
    }
}
