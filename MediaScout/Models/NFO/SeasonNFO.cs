using System.IO;
using System.Xml.Serialization;

//
// season.nfo as read by Emby/Jellyfin: a title and a plot per season folder. Kodi has no equivalent file
// (it takes season titles from <namedseason> in tvshow.nfo), and Plex largely ignores it.
//
namespace MediaScout.Models.NFO
{
    [XmlRoot("season")]
    public class SeasonNFO
    {
        [XmlElement("title")]
        public string? Title { get; set; }

        [XmlElement("plot")]
        public string? Plot { get; set; }

        [XmlElement("seasonnumber")]
        public string? SeasonNumber { get; set; }

        public void Save(string filePath)
        {
            Helpers.AtomicFile.Write(filePath, textWriter => new XmlSerializer(typeof(SeasonNFO)).Serialize(textWriter, this));
        }

        public static SeasonNFO? TryLoad(string filePath)
        {
            if (!File.Exists(filePath))
            {
                return null;
            }

            try
            {
                XmlSerializer xmlSerializer = new(typeof(SeasonNFO));
                using StreamReader reader = new(filePath);
                return (SeasonNFO?)xmlSerializer.Deserialize(reader);
            }
            catch
            {
                // A hand-edited or foreign season.nfo that doesn't parse is just treated as absent.
                return null;
            }
        }
    }
}
