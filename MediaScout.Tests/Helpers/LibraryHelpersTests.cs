using System;
using System.IO;
using System.Xml.Serialization;
using MediaScout.Helpers;
using MediaScout.Models.XML;
using Xunit;

namespace MediaScout.Tests
{
    public class LibrarySearchTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "MediaScoutGenreSearch_" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, recursive: true);
            }
        }

        [Fact]
        public void AListedMovieOffersItsGenresBeforeItHasBeenSelected()
        {
            // A movie is listed with only its folder's name; its metadata is read when it is selected. Searching by genre must
            // not have to wait for that.
            string movieFolder = Path.Combine(_folder, "Heat (1995)");
            Directory.CreateDirectory(movieFolder);
            using (StreamWriter writer = new(Path.Combine(movieFolder, "mymovies.xml")))
            {
                new XmlSerializer(typeof(MovieXML)).Serialize(writer, new MovieXML { Genres = [new GenreXML { Name = "Thriller" }] });
            }

            GUITypes.Movie movie = new(movieFolder, "Heat (1995)", false);

            Assert.Empty(movie.GenreCollection ?? []);
            Assert.True(LibrarySearch.Matches(movie.Name, movie.Year, movie.GenreNames, "thrill"));

            movie.Load();

            Assert.Equal(["Thriller"], movie.GenreNames);
        }

        private static readonly string?[] Genres = ["Thriller"];

        [Theory]
        [InlineData("heat")]
        [InlineData("HEAT")]
        [InlineData("1995")]
        [InlineData("")]
        public void ATitleStaysInViewWhenTheTextIsInItsNameOrYear(string text)
        {
            Assert.True(LibrarySearch.Matches("Heat", "1995", Genres, text));
        }

        [Theory]
        [InlineData("Thriller")]
        [InlineData("thrill")]
        [InlineData("LER")]
        public void ATitleStaysInViewWhenTheTextIsPartOfOneOfItsGenres(string text)
        {
            Assert.True(LibrarySearch.Matches("Heat", "1995", Genres, text));
        }

        [Fact]
        public void AGenreWithoutANameDoesNotMatch()
        {
            Assert.False(LibrarySearch.Matches("Heat", "1995", [null], "Thriller"));
        }

        [Theory]
        [InlineData("alien")]
        [InlineData("2001")]
        public void ATitleLeavesViewWhenTheTextIsNotInItsNameOrYear(string text)
        {
            Assert.False(LibrarySearch.Matches("Heat", "1995", Genres, text));
        }

        [Fact]
        public void ATitleWithNoYearOrGenresIsMatchedByNameOnly()
        {
            Assert.True(LibrarySearch.Matches("Heat", null, null, "ea"));
            Assert.False(LibrarySearch.Matches("Heat", null, null, "1995"));
        }
    }

    public class LibraryLinksTests
    {
        [Fact]
        public void AMatchedShowOpensItsPageById()
        {
            Assert.Equal("https://www.thetvdb.com/dereferrer/series/12345", LibraryLinks.TvdbSeries("12345", "Slow Horses"));
        }

        [Fact]
        public void AShowWithoutAnIdIsSearchedForByNameOnly()
        {
            Assert.Equal("https://www.thetvdb.com/search?query=Slow%20Horses", LibraryLinks.TvdbSeries(null, "Slow Horses"));
            Assert.Equal("https://www.thetvdb.com/search?query=The%20Bridge", LibraryLinks.TvdbSeries(null, "The Bridge (2011)"));
        }

        [Fact]
        public void AMovieOpensItsPageByIdOrIsSearchedFor()
        {
            Assert.Equal("https://www.themoviedb.org/movie/949", LibraryLinks.TmdbMovie("949", "Heat"));
            Assert.Equal("https://www.themoviedb.org/search?query=Heat", LibraryLinks.TmdbMovie(null, "Heat"));
        }

        [Fact]
        public void ABracketedYearInTheFolderNameIsLeftOutOfTheSearch()
        {
            Assert.Equal("https://www.themoviedb.org/search?query=300", LibraryLinks.TmdbMovie(null, "300 (2007)"));
        }

        [Fact]
        public void ANameWithSpecialCharactersIsEscaped()
        {
            Assert.Equal("https://www.themoviedb.org/search?query=Tom%20%26%20Jerry", LibraryLinks.TmdbMovie(null, "Tom & Jerry"));
        }
    }
}
