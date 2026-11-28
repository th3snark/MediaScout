using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using System.Xml.Serialization;
using MediaScout.Extensions;
using MediaScout.Models.NFO;
using MediaScout.Models.XML;
using MediaScout.Tests.Support;
using Xunit;

namespace MediaScout.Tests
{
    // The .nfo files carry the IDs, the rating with its source and (movies) the full release date in the form Kodi, Plex's NFO agent
    // and Jellyfin read, beside the older <id>, <rating> and <year> that other readers and the app's own editor still use.
    public class NfoModernTagsTests
    {
        private static MovieXML Matrix() => new()
        {
            ID = "603",
            IMDBID = "tt0133093",
            Title = "The Matrix",
            Year = "1999",
            ReleaseDate = "1999-03-30",
            Rating = "8.2",
            RatingCount = "25000",
        };

        private static XElement SaveMovie(ScoutHarness lib, MovieXML movie)
        {
            movie.SaveNFO(lib.Root);
            return XDocument.Load(movie.GetNFOFilePath(lib.Root)).Root!;
        }

        private static (string? Type, string? Default, string Value)[] UniqueIds(XElement root) =>
            [.. root.Elements("uniqueid").Select(e => ((string?)e.Attribute("type"), (string?)e.Attribute("default"), e.Value))];

        #region Movies

        [Fact]
        public void Movie_WritesUniqueIds_Ratings_AndPremiered_BesideTheOlderTags()
        {
            using ScoutHarness lib = new();

            XElement root = SaveMovie(lib, Matrix());

            Assert.Equal([("tmdb", "true", "603"), ("imdb", null, "tt0133093")], UniqueIds(root));
            XElement rating = Assert.Single(root.Element("ratings")!.Elements("rating"));
            Assert.Equal("themoviedb", (string?)rating.Attribute("name"));
            Assert.Equal("10", (string?)rating.Attribute("max"));
            Assert.Equal("true", (string?)rating.Attribute("default"));
            Assert.Equal("8.2", rating.Element("value")!.Value);
            Assert.Equal("25000", rating.Element("votes")!.Value);
            Assert.Equal("1999-03-30", root.Element("premiered")!.Value);

            // The older tags are all still there.
            Assert.Equal("603", root.Element("id")!.Value);
            Assert.Equal("8.2", root.Element("rating")!.Value);
            Assert.Equal("1999", root.Element("year")!.Value);
        }

        [Fact]
        public void Movie_WithNothingToSay_WritesNoEmptyElements()
        {
            using ScoutHarness lib = new();

            XElement root = SaveMovie(lib, new MovieXML { ID = "603", Title = "The Matrix", Year = "1999", ReleaseDate = "1999", Rating = "0" });

            Assert.Equal([("tmdb", "true", "603")], UniqueIds(root));
            Assert.Null(root.Element("ratings"));
            Assert.Null(root.Element("premiered"));
        }

        [Fact]
        public void Movie_WithNoId_WritesNoUniqueId()
        {
            using ScoutHarness lib = new();

            XElement root = SaveMovie(lib, new MovieXML { Title = "Home Video", Year = "2020" });

            Assert.Empty(root.Elements("uniqueid"));
        }

        [Fact]
        public void Movie_SavedAgain_IsTheSameFile()
        {
            using ScoutHarness lib = new();
            MovieXML movie = Matrix();
            movie.SaveNFO(lib.Root);
            string path = movie.GetNFOFilePath(lib.Root);
            byte[] first = File.ReadAllBytes(path);

            MovieNFO loaded = Load<MovieNFO>(path);
            loaded.Save(path);

            Assert.Equal(first, File.ReadAllBytes(path));
        }

        // The editor saves the loaded NFO after changing the plain fields; the newer tags must follow, not keep the old values.
        [Fact]
        public void Movie_EditedInTheApp_KeepsTheNewerTagsInStep()
        {
            using ScoutHarness lib = new();
            MovieXML movie = Matrix();
            movie.SaveNFO(lib.Root);
            string path = movie.GetNFOFilePath(lib.Root);

            MovieNFO loaded = Load<MovieNFO>(path);
            (loaded.ID, loaded.Rating, loaded.Year) = ("999", "9.1", "2000");
            loaded.Save(path);

            XElement root = XDocument.Load(path).Root!;
            Assert.Equal([("tmdb", "true", "999"), ("imdb", null, "tt0133093")], UniqueIds(root));
            XElement rating = Assert.Single(root.Element("ratings")!.Elements("rating"));
            Assert.Equal("9.1", rating.Element("value")!.Value);
            Assert.Equal("25000", rating.Element("votes")!.Value);
            Assert.Null(root.Element("premiered")); // 1999-03-30 no longer agrees with the year 2000, so the year speaks alone
            Assert.Equal("2000", root.Element("year")!.Value);
        }

        [Fact]
        public void Movie_EditedWithTheSameYear_KeepsTheFullDate()
        {
            using ScoutHarness lib = new();
            MovieXML movie = Matrix();
            movie.SaveNFO(lib.Root);
            string path = movie.GetNFOFilePath(lib.Root);

            MovieNFO loaded = Load<MovieNFO>(path);
            loaded.Plot = "A hacker learns the truth.";
            loaded.Save(path);

            Assert.Equal("1999-03-30", XDocument.Load(path).Root!.Element("premiered")!.Value);
        }

        // A file written before these tags existed still loads, and picks up the IDs and rating from the plain tags when it is saved.
        [Fact]
        public void Movie_FromAnOlderFile_GainsTheNewerTagsOnSave()
        {
            using ScoutHarness lib = new();
            string path = lib.File("movie.nfo", "<movie><id>603</id><title>The Matrix</title><rating>8.2</rating><year>1999</year></movie>");

            MovieNFO loaded = Load<MovieNFO>(path);
            Assert.Empty(loaded.UniqueIds ?? []);
            loaded.Save(path);

            XElement root = XDocument.Load(path).Root!;
            Assert.Equal([("tmdb", "true", "603")], UniqueIds(root));
            Assert.Equal("8.2", root.Element("ratings")!.Element("rating")!.Element("value")!.Value);
        }

        [Fact]
        public void Movie_FromAnotherTool_KeepsItsOwnDefaultId_AndItsImdbRating()
        {
            using ScoutHarness lib = new();
            string path = lib.File("movie.nfo",
                "<movie><title>The Matrix</title><uniqueid type=\"imdb\" default=\"true\">tt0133093</uniqueid>"
                + "<ratings><rating name=\"imdb\" max=\"10\" default=\"true\"><value>8.7</value><votes>2000000</votes></rating></ratings></movie>");

            MovieNFO loaded = Load<MovieNFO>(path);
            (loaded.ID, loaded.Rating) = ("603", "8.2");
            loaded.Save(path);

            XElement root = XDocument.Load(path).Root!;
            Assert.Equal([("imdb", "true", "tt0133093"), ("tmdb", null, "603")], UniqueIds(root));
            XElement[] ratings = [.. root.Element("ratings")!.Elements("rating")];
            Assert.Equal(["imdb", "themoviedb"], ratings.Select(r => (string?)r.Attribute("name")));
            Assert.Equal(["true", null], ratings.Select(r => (string?)r.Attribute("default")));
        }

        #endregion

        // Genre, studio, director and writer are one tag per value, as Kodi, Plex's NFO agent, Jellyfin and Emby read them.
        [Fact]
        public void Movie_WritesOneTagPerGenreStudioDirectorAndWriter()
        {
            using ScoutHarness lib = new();
            MovieXML movie = Matrix();
            movie.Genres = [new GenreXML { Name = "Action" }, new GenreXML { Name = "Science Fiction" }];
            movie.Studios = [new StudioXML { Name = "Warner Bros. Pictures" }, new StudioXML { Name = "Village Roadshow" }];
            movie.Persons =
            [
                new PersonXML { Name = "Lana Wachowski", Type = "Crew", Role = "Director" },
                new PersonXML { Name = "Lilly Wachowski", Type = "Crew", Role = "Director" },
                new PersonXML { Name = "Lilly Wachowski", Type = "Crew", Role = "Writer" },
            ];

            XElement root = SaveMovie(lib, movie);

            Assert.Equal(["Action", "Science Fiction"], root.Elements("genre").Select(e => e.Value));
            Assert.Equal(["Warner Bros. Pictures", "Village Roadshow"], root.Elements("studio").Select(e => e.Value));
            Assert.Equal(["Lana Wachowski", "Lilly Wachowski"], root.Elements("director").Select(e => e.Value));
            Assert.Equal(["Lilly Wachowski"], root.Elements("credits").Select(e => e.Value));
            Assert.DoesNotContain(root.Elements(), e => e.Value.Contains('|'));
        }

        [Fact]
        public void Movie_WithNoGenres_WritesNoEmptyGenreTag()
        {
            using ScoutHarness lib = new();

            XElement root = SaveMovie(lib, Matrix());

            Assert.Empty(root.Elements("genre"));
            Assert.Empty(root.Elements("studio"));
        }

        // A file written before this keeps working: its one "|Action||Drama|" tag is read as two genres, and saved as two tags.
        [Fact]
        public void Movie_FromAnOlderFile_SplitsThePipeString_AndSavesItAsSeparateTags()
        {
            using ScoutHarness lib = new();
            string path = lib.File("movie.nfo", "<movie><title>The Matrix</title><genre>|Action||Science Fiction|</genre><studio>|Warner Bros.|</studio></movie>");

            MovieNFO loaded = Load<MovieNFO>(path);
            Assert.Equal("|Action||Science Fiction|", loaded.Genre);
            Assert.Equal(["Action", "Science Fiction"], MediaScout.Helpers.ListHelper.BuildGenreArrayFromString(loaded.Genre).Select(g => g.Name));
            loaded.Save(path);

            XElement root = XDocument.Load(path).Root!;
            Assert.Equal(["Action", "Science Fiction"], root.Elements("genre").Select(e => e.Value));
            Assert.Equal(["Warner Bros."], root.Elements("studio").Select(e => e.Value));
        }

        // Another tool's repeated tags, and Kodi's " / " form, read as separate values too.
        [Theory]
        [InlineData("<movie><genre>Action</genre><genre>Drama</genre></movie>")]
        [InlineData("<movie><genre>Action / Drama</genre></movie>")]
        public void Movie_RepeatedOrSlashSeparatedGenres_AreReadAsSeparateValues(string xml)
        {
            using ScoutHarness lib = new();
            string path = lib.File("movie.nfo", xml);

            Assert.Equal("|Action||Drama|", Load<MovieNFO>(path).Genre);
        }

        #region TV shows and episodes

        [Fact]
        public void TVShow_WritesUniqueIds_AndRating_BesideTheOlderTags()
        {
            using ScoutHarness lib = new();
            TVShowXML show = new() { ID = "75978", IMDBID = "tt0903747", SeriesName = "Breaking Bad", FirstAired = "2008-01-20", Rating = "8.9", RatingCount = "12000" };

            show.SaveNFO(lib.Root);
            XElement root = XDocument.Load(show.GetNFOFilePath(lib.Root)).Root!;

            Assert.Equal([("tvdb", "true", "75978"), ("imdb", null, "tt0903747")], UniqueIds(root));
            XElement rating = Assert.Single(root.Element("ratings")!.Elements("rating"));
            Assert.Equal(("themoviedb", "10", "true", "8.9", "12000"),
                ((string?)rating.Attribute("name"), (string?)rating.Attribute("max"), (string?)rating.Attribute("default"), rating.Element("value")!.Value, rating.Element("votes")!.Value));
            Assert.Equal("75978", root.Element("id")!.Value);
            Assert.Equal("8.9", root.Element("rating")!.Value);
            Assert.Equal("2008-01-20", root.Element("premiered")!.Value);
        }

        [Fact]
        public void TVShow_WithoutARating_WritesNoRatingsElement()
        {
            using ScoutHarness lib = new();
            TVShowXML show = new() { ID = "75978", SeriesName = "Breaking Bad" };

            show.SaveNFO(lib.Root);
            XElement root = XDocument.Load(show.GetNFOFilePath(lib.Root)).Root!;

            Assert.Equal([("tvdb", "true", "75978")], UniqueIds(root));
            Assert.Null(root.Element("ratings"));
        }

        [Fact]
        public void Episode_WritesItsTvdbId_BesideTheOlderTag()
        {
            using ScoutHarness lib = new();
            EpisodeXML episode = new() { ID = "349232", EpisodeName = "Pilot", SeasonNumber = "1", EpisodeNumber = "1" };

            episode.SaveNFO(lib.Root, "Show - 01x01 - Pilot");
            XElement root = XDocument.Load(episode.GetNFOFilePath(lib.Root, "Show - 01x01 - Pilot")).Root!;

            Assert.Equal([("tvdb", "true", "349232")], UniqueIds(root));
            Assert.Equal("349232", root.Element("id")!.Value);
        }

        #endregion

        #region NfoTagSync

        [Theory]
        [InlineData("8.2", "8.2")]
        [InlineData("8", "8")]
        [InlineData(" 7.50 ", "7.50")]
        [InlineData("0", null)]
        [InlineData("-1", null)]
        [InlineData("", null)]
        [InlineData(null, null)]
        [InlineData("not a number", null)]
        public void NormalizeRating_IsInvariantText_OrNothing(string? rating, string? expected) =>
            Assert.Equal(expected, NfoTagSync.NormalizeRating(rating));

        [Fact]
        public void WithUniqueId_AnEmptyValue_RemovesThatEntry_AndNullsAnEmptyList()
        {
            var ids = NfoTagSync.WithUniqueId(NfoTagSync.WithUniqueId(null, "tmdb", "603", makeDefault: true), "imdb", "tt1", makeDefault: false);

            ids = NfoTagSync.WithUniqueId(ids, "imdb", " ", makeDefault: false);
            Assert.Equal(["tmdb"], ids!.Select(i => i.Type));

            Assert.Null(NfoTagSync.WithUniqueId(ids, "tmdb", null, makeDefault: true));
        }

        [Fact]
        public void WithRating_AnUnreadableRating_LeavesTheListAsItWas()
        {
            Assert.Null(NfoTagSync.WithRating(null, "themoviedb", "0"));
            List<RatingNFO> existing = [new RatingNFO { Name = "imdb", Value = "7.7", Default = "true" }];
            Assert.Same(existing, NfoTagSync.WithRating(existing, "themoviedb", "n/a"));
        }

        #endregion

        private static T Load<T>(string path)
        {
            using StreamReader reader = new(path);
            return (T)new XmlSerializer(typeof(T)).Deserialize(reader)!;
        }
    }
}
