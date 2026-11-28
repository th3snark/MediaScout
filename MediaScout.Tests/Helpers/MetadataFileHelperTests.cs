using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Serialization;
using MediaScout.Helpers;
using MediaScout.Models.NFO;
using MediaScout.Models.XML;
using Xunit;

namespace MediaScout.Tests
{
    public class MetadataFileHelperTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "MediaScoutMetaFile_" + Guid.NewGuid().ToString("N"));

        public MetadataFileHelperTests() => Directory.CreateDirectory(_folder);

        public void Dispose()
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, recursive: true);
            }
        }

        private string WriteEpisode(string id)
        {
            string path = Path.Combine(_folder, "ep.xml");
            using StreamWriter writer = new(path);
            new XmlSerializer(typeof(EpisodeXML)).Serialize(writer, new EpisodeXML { ID = id });
            return path;
        }

        [Fact]
        public void AFileThatIsNotThereIsNotLoadedAndNothingIsApplied()
        {
            bool applied = false;

            bool loaded = MetadataFileHelper.TryLoad<EpisodeXML>(Path.Combine(_folder, "missing.xml"), _ => applied = true);

            Assert.False(loaded);
            Assert.False(applied);
        }

        [Fact]
        public void ANullPathIsTreatedAsNoFile()
        {
            Assert.False(MetadataFileHelper.TryLoad<EpisodeXML>(null, _ => { }));
        }

        [Fact]
        public void AValidFileIsReadAndHandedOver()
        {
            string? id = null;

            bool loaded = MetadataFileHelper.TryLoad<EpisodeXML>(WriteEpisode("42"), episode => id = episode.ID);

            Assert.True(loaded);
            Assert.Equal("42", id);
        }

        [Fact]
        public void AFileThatCannotBeParsedIsNotLoaded()
        {
            string path = Path.Combine(_folder, "bad.xml");
            File.WriteAllText(path, "<Item><id>1");

            Assert.False(MetadataFileHelper.TryLoad<EpisodeXML>(path, _ => { }));
        }

        [Fact]
        public void AFailureWhileApplyingTheFileIsReportedNotThrown()
        {
            Assert.False(MetadataFileHelper.TryLoad<EpisodeXML>(WriteEpisode("7"), _ => throw new InvalidOperationException("nope")));
        }

        [Fact]
        public void TheXmlIsTriedFirst_AndTheNfoOnlyWhenItFails()
        {
            List<string> tried = [];

            bool loaded = MetadataFileHelper.LoadNewestFirst(null, null, () => { tried.Add("xml"); return false; }, () => { tried.Add("nfo"); return true; });

            Assert.True(loaded);
            Assert.Equal(["xml", "nfo"], tried);
        }

        [Fact]
        public void ANewerNfoIsTriedFirst_AndTheXmlIsNotTouchedWhenItLoads()
        {
            string xml = Path.Combine(_folder, "a.xml");
            string nfo = Path.Combine(_folder, "a.nfo");
            File.WriteAllText(xml, "<x/>");
            File.WriteAllText(nfo, "<x/>");
            File.SetLastWriteTimeUtc(xml, DateTime.UtcNow.AddMinutes(-10));
            List<string> tried = [];

            bool loaded = MetadataFileHelper.LoadNewestFirst(xml, nfo, () => { tried.Add("xml"); return true; }, () => { tried.Add("nfo"); return true; });

            Assert.True(loaded);
            Assert.Equal(["nfo"], tried);
        }

        [Fact]
        public void NothingLoadedMeansFalse()
        {
            Assert.False(MetadataFileHelper.LoadNewestFirst(null, null, () => false, () => false));
        }

        [Fact]
        public void AnElementIsAddedWhenMissing_AndReplacedWhenPresent()
        {
            string path = Path.Combine(_folder, "ep.xml");
            File.WriteAllText(path, "<Item><id>1</id></Item>");

            MetadataFileHelper.SetElementText(path, "FileName", "thumb.jpg");
            Assert.Equal("thumb.jpg", System.Xml.Linq.XDocument.Load(path).Root!.Element("FileName")!.Value);

            MetadataFileHelper.SetElementText(path, "FileName", "other.jpg");
            System.Xml.Linq.XElement root = System.Xml.Linq.XDocument.Load(path).Root!;
            Assert.Equal("other.jpg", root.Element("FileName")!.Value);
            Assert.Single(root.Elements("FileName"));
            Assert.Equal("1", root.Element("id")!.Value);
        }

        [Fact]
        public void SettingAnElementInAFileThatIsNotThereDoesNothing()
        {
            string path = Path.Combine(_folder, "missing.xml");

            MetadataFileHelper.SetElementText(path, "FileName", "thumb.jpg");

            Assert.False(File.Exists(path));
        }

        private static string? PeekId(string? xml, string? nfo) =>
            MetadataFileHelper.PeekSavedId<TVShowXML, TVShowNFO>(xml, nfo, x => x.ID, n => n.ID);

        [Fact]
        public void ThePeekedIdComesFromTheXmlFirst()
        {
            string xml = WriteTvShowXml("series.xml", "11");
            string nfo = WriteTvShowNfo("tvshow.nfo", "22");

            Assert.Equal("11", PeekId(xml, nfo));
        }

        [Fact]
        public void TheNfoIsUsedWhenTheXmlHasNoId_OrIsNotThere()
        {
            string nfo = WriteTvShowNfo("tvshow.nfo", "22");

            Assert.Equal("22", PeekId(WriteTvShowXml("series.xml", string.Empty), nfo));
            Assert.Equal("22", PeekId(Path.Combine(_folder, "missing.xml"), nfo));
        }

        [Fact]
        public void AnUnreadableXmlMeansTheIdIsUnknown_EvenWithAGoodNfo()
        {
            string bad = Path.Combine(_folder, "series.xml");
            File.WriteAllText(bad, "<tvshow><id>1");

            Assert.Null(PeekId(bad, WriteTvShowNfo("tvshow.nfo", "22")));
        }

        [Fact]
        public void NoFilesMeansNoId()
        {
            Assert.Null(PeekId(null, null));
        }

        private static IReadOnlyList<string> PeekGenres(string? xml, string? nfo) =>
            MetadataFileHelper.PeekGenres<MovieXML, MovieNFO>(xml, nfo, x => x.Genres.ConvertAll(g => g.Name), n => n.GenreTags);

        [Fact]
        public void TheGenresPeekedComeFromTheXml_AndFromTheNfoWhenTheXmlHasNone()
        {
            string xml = Path.Combine(_folder, "mymovies.xml");
            string nfo = Path.Combine(_folder, "movie.nfo");
            using (StreamWriter writer = new(xml))
            {
                new XmlSerializer(typeof(MovieXML)).Serialize(writer, new MovieXML { Genres = [new GenreXML { Name = "Comedy" }, new GenreXML { Name = "Drama" }] });
            }

            using (StreamWriter writer = new(nfo))
            {
                new XmlSerializer(typeof(MovieNFO)).Serialize(writer, new MovieNFO { Genre = "Thriller" });
            }

            File.SetLastWriteTimeUtc(nfo, File.GetLastWriteTimeUtc(xml).AddMinutes(-1));

            Assert.Equal(["Comedy", "Drama"], PeekGenres(xml, nfo));
            Assert.Equal(["Thriller"], PeekGenres(Path.Combine(_folder, "missing.xml"), nfo));
        }

        [Fact]
        public void TheNewerFilesGenresWin()
        {
            string xml = Path.Combine(_folder, "mymovies.xml");
            string nfo = Path.Combine(_folder, "movie.nfo");
            using (StreamWriter writer = new(xml))
            {
                new XmlSerializer(typeof(MovieXML)).Serialize(writer, new MovieXML { Genres = [new GenreXML { Name = "Comedy" }] });
            }

            using (StreamWriter writer = new(nfo))
            {
                new XmlSerializer(typeof(MovieNFO)).Serialize(writer, new MovieNFO { Genre = "Thriller" });
            }

            File.SetLastWriteTimeUtc(nfo, File.GetLastWriteTimeUtc(xml).AddMinutes(1));

            Assert.Equal(["Thriller"], PeekGenres(xml, nfo));
        }

        [Fact]
        public void UnreadableOrMissingFilesGiveNoGenres()
        {
            string bad = Path.Combine(_folder, "mymovies.xml");
            File.WriteAllText(bad, "<Title><Genres>");

            Assert.Empty(PeekGenres(bad, null));
            Assert.Empty(PeekGenres(null, null));
        }

        private string WriteTvShowXml(string name, string id)
        {
            string path = Path.Combine(_folder, name);
            using StreamWriter writer = new(path);
            new XmlSerializer(typeof(TVShowXML)).Serialize(writer, new TVShowXML { ID = id });
            return path;
        }

        private string WriteTvShowNfo(string name, string id)
        {
            string path = Path.Combine(_folder, name);
            using StreamWriter writer = new(path);
            new XmlSerializer(typeof(TVShowNFO)).Serialize(writer, new TVShowNFO { ID = id });
            return path;
        }
    }
}
