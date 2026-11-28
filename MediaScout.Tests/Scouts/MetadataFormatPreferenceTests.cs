using System;
using System.IO;
using MediaScout.GUITypes;
using MediaScout.Helpers;
using MediaScout.Models.NFO;
using MediaScout.Models.XML;
using Xunit;

namespace MediaScout.Tests
{
    // A title re-matched under one metadata format must not be hidden by a leftover file of the other format: when both
    // mymovies.xml / movie.nfo (series.xml / tvshow.nfo, an episode's .xml / .nfo) are on disk, Load() shows the one written last.
    public class MetadataFormatPreferenceTests : IDisposable
    {
        private static readonly DateTime Old = new(2026, 8, 31, 12, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime New = new(2026, 11, 15, 16, 48, 0, DateTimeKind.Utc);

        private readonly string _dir = Path.Combine(Path.GetTempPath(), "MediaScoutFormatPreference_" + Guid.NewGuid().ToString("N"));

        public MetadataFormatPreferenceTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }

        private string WriteMovieXml(string id, string title, string year, DateTime written)
        {
            new MovieXML { ID = id, Title = title, Year = year, Overview = title + " plot" }.SaveXML(_dir);
            string path = Path.Combine(_dir, "mymovies.xml");
            File.SetLastWriteTimeUtc(path, written);
            return path;
        }

        private string WriteMovieNfo(string id, string title, string year, DateTime written)
        {
            string path = Path.Combine(_dir, "movie.nfo");
            new MovieNFO { ID = id, Title = title, Year = year, Plot = title + " plot" }.Save(path);
            File.SetLastWriteTimeUtc(path, written);
            return path;
        }

        private Movie LoadMovie()
        {
            Movie movie = new(_dir, "Psycho", false);
            movie.Load();
            return movie;
        }

        [Fact]
        public void Movie_ANewerNfo_BeatsAnOlderLeftoverXml()
        {
            WriteMovieXml("426", "Vertigo", "1958", Old);
            WriteMovieNfo("539", "Psycho", "1960", New);

            Movie movie = LoadMovie();

            Assert.Equal(("539", "Psycho", "Psycho plot", "1960"), (movie.ID, movie.Name, movie.Description, movie.Year));
        }

        [Fact]
        public void Movie_ANewerXml_BeatsAnOlderNfo()
        {
            WriteMovieNfo("426", "Vertigo", "1958", Old);
            WriteMovieXml("539", "Psycho", "1960", New);

            Movie movie = LoadMovie();

            Assert.Equal(("539", "Psycho"), (movie.ID, movie.Name));
        }

        [Fact]
        public void Movie_BothWrittenTogether_KeepsTheXmlFirstOrder()
        {
            WriteMovieXml("426", "Vertigo", "1958", New);
            WriteMovieNfo("539", "Psycho", "1960", New);

            Assert.Equal("Vertigo", LoadMovie().Name);
        }

        [Fact]
        public void Movie_WithOneFile_LoadsIt()
        {
            WriteMovieNfo("539", "Psycho", "1960", New);
            Assert.Equal("Psycho", LoadMovie().Name);

            File.Delete(Path.Combine(_dir, "movie.nfo"));
            WriteMovieXml("426", "Vertigo", "1958", Old);
            Assert.Equal("Vertigo", LoadMovie().Name);
        }

        [Fact]
        public void Movie_ACorruptNewerNfo_FallsBackToTheOlderXml()
        {
            WriteMovieXml("426", "Vertigo", "1958", Old);
            string nfo = Path.Combine(_dir, "movie.nfo");
            File.WriteAllText(nfo, "<movie><title>not closed");
            File.SetLastWriteTimeUtc(nfo, New);

            Movie movie = LoadMovie();

            Assert.Equal(("426", "Vertigo"), (movie.ID, movie.Name));
        }

        [Fact]
        public void TVShow_ANewerNfo_BeatsAnOlderLeftoverXml()
        {
            new TVShowXML { ID = "1", Title = "Old Show" }.SaveXML(_dir);
            File.SetLastWriteTimeUtc(Path.Combine(_dir, "series.xml"), Old);
            string nfo = Path.Combine(_dir, "tvshow.nfo");
            new TVShowNFO { ID = "2", Title = "New Show" }.Save(nfo);
            File.SetLastWriteTimeUtc(nfo, New);

            TVShow show = new(_dir, "New Show", false);
            show.Load();

            Assert.Equal(("2", "New Show"), (show.ID, show.Name));
        }

        [Fact]
        public void Episode_ANewerNfo_BeatsAnOlderLeftoverXml()
        {
            string xml = Path.Combine(_dir, "ep.xml");
            string nfo = Path.Combine(_dir, "ep.nfo");
            using (StreamWriter writer = new(xml))
            {
                new System.Xml.Serialization.XmlSerializer(typeof(EpisodeXML)).Serialize(writer, new EpisodeXML { ID = "1", EpisodeName = "Old Title" });
            }

            File.SetLastWriteTimeUtc(xml, Old);
            new EpisodeNFO { ID = "2", Title = "New Title" }.Save(nfo);
            File.SetLastWriteTimeUtc(nfo, New);

            Episode episode = new(Path.Combine(_dir, "ep.mkv"), "ep", new Season(_dir, "Season 1", new TVShow(_dir, "Show", false), false)) { XMLFile = xml, NFOFile = nfo };
            episode.Load();

            Assert.Equal(("2", "New Title"), (episode.ID, episode.EpisodeName));
        }

        [Fact]
        public void NfoIsNewer_IsFalseForMissingFilesAndTies()
        {
            string xml = Path.Combine(_dir, "a.xml");
            string nfo = Path.Combine(_dir, "a.nfo");
            Assert.False(MetadataFileHelper.NfoIsNewer(xml, nfo));
            Assert.False(MetadataFileHelper.NfoIsNewer(null, nfo));

            File.WriteAllText(xml, "x");
            File.WriteAllText(nfo, "x");
            File.SetLastWriteTimeUtc(xml, New);
            File.SetLastWriteTimeUtc(nfo, New);
            Assert.False(MetadataFileHelper.NfoIsNewer(xml, nfo));

            File.SetLastWriteTimeUtc(nfo, New.AddSeconds(1));
            Assert.True(MetadataFileHelper.NfoIsNewer(xml, nfo));
        }
    }
}
