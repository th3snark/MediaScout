using System;
using System.IO;
using MediaScout.GUITypes;
using MediaScout.Helpers;
using MediaScout.Models.NFO;
using MediaScout.Models.XML;
using Xunit;

namespace MediaScout.Tests
{
    // Which backdrop file is shown when both exist, and the actors both metadata models carry after Load() when only one
    // of mymovies.xml / movie.nfo (series.xml / tvshow.nfo) is on disk.
    public class BackdropAndActorSyncTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "MediaScoutBackdropActors_" + Guid.NewGuid().ToString("N"));

        public BackdropAndActorSyncTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }

        private string Touch(string name)
        {
            string path = Path.Combine(_dir, name);
            File.WriteAllText(path, "x");
            return path;
        }

        [Theory]
        [InlineData(true, true, "backdrop.jpg")]
        [InlineData(true, false, "backdrop.jpg")]
        [InlineData(false, true, "fanart.jpg")]
        [InlineData(false, false, "backdrop.jpg")]
        public void BothBackdropsExist_TheEnabledFormatsFileIsShown(bool myMovies, bool xbmc, string expected)
        {
            Touch("backdrop.jpg");
            Touch("fanart.jpg");

            Assert.Equal(Path.Combine(_dir, expected), FileSystemHelper.FindExistingBackdrop(_dir, myMovies, xbmc));
        }

        [Theory]
        [InlineData(false, true)]
        [InlineData(true, false)]
        public void OnlyOneBackdropExists_ItIsShownWhateverTheSettings(bool myMovies, bool xbmc)
        {
            Touch("fanart.jpg");
            Assert.Equal(Path.Combine(_dir, "fanart.jpg"), FileSystemHelper.FindExistingBackdrop(_dir, myMovies, xbmc));

            File.Delete(Path.Combine(_dir, "fanart.jpg"));
            Touch("backdrop.jpg");
            Assert.Equal(Path.Combine(_dir, "backdrop.jpg"), FileSystemHelper.FindExistingBackdrop(_dir, myMovies, xbmc));
        }

        [Fact]
        public void NoBackdrop_ReturnsNull()
        {
            Assert.Null(FileSystemHelper.FindExistingBackdrop(_dir, true, true));
        }

        [Fact]
        public void Movie_WithOnlyTheNfo_CarriesItsActorsInTheXmlModelToo()
        {
            MovieNFO nfo = new() { ID = "7", Title = "Heat" };
            nfo.Actors.Add(new PersonNFO { Name = "Al Pacino", Role = "Hanna" });
            nfo.Save(Path.Combine(_dir, "movie.nfo"));

            Movie movie = new(_dir, "Heat", false);
            movie.Load();

            PersonXML person = Assert.Single(movie.MovieXML.Persons);
            Assert.Equal(("Al Pacino", "Actor", "Hanna"), (person.Name, person.Type, person.Role));
            Assert.Single(movie.ActorCollection!);
        }

        [Fact]
        public void Movie_WithOnlyTheXml_CarriesItsActorsInTheNfoModelToo_AndNotItsCrew()
        {
            MovieXML xml = new() { ID = "7", Title = "Heat" };
            xml.Persons.Add(new PersonXML { Name = "Al Pacino", Type = "Actor", Role = "Hanna" });
            xml.Persons.Add(new PersonXML { Name = "Michael Mann", Type = "Crew", Role = "Director" });
            xml.SaveXML(_dir);

            Movie movie = new(_dir, "Heat", false);
            movie.Load();

            PersonNFO actor = Assert.Single(movie.MovieNFO.Actors);
            Assert.Equal(("Al Pacino", "Hanna"), (actor.Name, actor.Role));
            Assert.Single(movie.CrewCollection!);
        }

        [Fact]
        public void Movie_Load_IsRepeatable_AndNeverDuplicatesOrOverwrites()
        {
            MovieNFO nfo = new() { ID = "7", Title = "Heat" };
            nfo.Actors.Add(new PersonNFO { Name = "Al Pacino", Role = "Hanna" });
            nfo.Save(Path.Combine(_dir, "movie.nfo"));

            Movie movie = new(_dir, "Heat", false);
            movie.Load();
            movie.Load();

            Assert.Single(movie.MovieXML.Persons);
            Assert.Single(movie.MovieNFO.Actors);
        }

        [Fact]
        public void TVShow_WithOnlyTheNfo_CarriesItsActorsInTheXmlModelToo()
        {
            TVShowNFO nfo = new() { ID = "9", Title = "The Bridge" };
            nfo.Actors.Add(new PersonNFO { Name = "Sofia Helin", Role = "Saga" });
            nfo.Save(Path.Combine(_dir, "tvshow.nfo"));

            TVShow show = new(_dir, "The Bridge", false);
            show.Load();

            PersonXML person = Assert.Single(show.TVShowXML.Persons);
            Assert.Equal(("Sofia Helin", "Actor", "Saga"), (person.Name, person.Type, person.Role));
        }

        [Fact]
        public void TVShow_WithOnlyTheXml_CarriesItsActorsInTheNfoModelToo()
        {
            TVShowXML xml = new() { ID = "9", Title = "The Bridge" };
            xml.Persons.Add(new PersonXML { Name = "Sofia Helin", Type = "Actor", Role = "Saga" });
            xml.Persons.Add(new PersonXML { Name = "Someone", Type = "Guest", Role = "Visitor" });
            xml.SaveXML(_dir);

            TVShow show = new(_dir, "The Bridge", false);
            show.Load();

            PersonNFO actor = Assert.Single(show.TVShowNFO.Actors);
            Assert.Equal(("Sofia Helin", "Saga"), (actor.Name, actor.Role));
        }
    }
}
