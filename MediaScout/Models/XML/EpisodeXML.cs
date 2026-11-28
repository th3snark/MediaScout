using System.IO;
using System.Xml;
using System.Xml.Serialization;

namespace MediaScout.Models.XML
{
    [XmlRoot("Item")]
    public class EpisodeXML
    {
        #region Properties

        [XmlElement("id")]
        public string? ID { get; set; }

        [XmlElement("EpisodeName")]
        public string? EpisodeName { get; set; }

        [XmlElement("EpisodeNumber")]
        public string? EpisodeNumber { get; set; }

        [XmlElement("FirstAired")]
        public string? FirstAired { get; set; }

        [XmlElement("GuestStars")]
        public string? GuestStars { get; set; }

        [XmlElement("Language")]
        public string? Language { get; set; }

        [XmlElement("Overview")]
        public string? Overview { get; set; }

        [XmlElement("ProductionCode")]
        public string? ProductionCode { get; set; }

        [XmlElement("Director")]
        public string? Director { get; set; }

        [XmlElement("Writer")]
        public string? Writer { get; set; }

        [XmlElement("SeasonNumber")]
        public string? SeasonNumber { get; set; }

        [XmlElement("SeasonID")]
        public string? SeasonID { get; set; }

        [XmlElement("SeriesID")]
        public string? SeriesID { get; set; }

        [XmlElement("LastUpdated")]
        public string? LastUpdated { get; set; }

        [XmlElement("FileName")]
        public string? PosterName { get; set; }

        [XmlElement("IMDB_ID")]
        public string? IMDBID { get; set; }

        [XmlElement("Rating")]
        public string? Rating { get; set; }

        [XmlElement("RatingCount")]
        public string? RatingCount { get; set; }

        [XmlIgnore]
        public string? PosterUrl { get; set; }

        // Left null for un-probed episodes - XmlSerializer omits a null reference element entirely,
        // so existing episode .xml files round-trip unchanged until reprocessed. See VideoTechInfoHelper.
        [XmlElement("StreamDetails")]
        public StreamDetailsXML? StreamDetails { get; set; }

        #endregion

        #region Public Routines

        /// <summary>The folder next to the episode that holds the MyMovies metadata files.</summary>
        public string GetMetadataFolder(string directory) => Path.Combine(directory, "metadata");

        public string GetXBMCThumbFileName(string fileName) => $"{fileName}.tbn";

        /// <summary>The thumbnail's own name when the metadata gave one, otherwise the episode id.</summary>
        public string GetMyMoviesThumbFileName() => PosterName ?? $"{ID}.jpg";

        public string GetXBMCThumbFilePath(string directory, string fileName) => Path.Combine(directory, GetXBMCThumbFileName(fileName));

        public string GetMyMoviesThumbFilePath(string directory) => Path.Combine(GetMetadataFolder(directory), GetMyMoviesThumbFileName());

        public string GetXMLFileName(string fileName) => $"{fileName}.xml";

        public string GetNFOFileName(string fileName) => $"{fileName}.nfo";

        public string GetXMLFilePath(string directory, string fileName) => Path.Combine(GetMetadataFolder(directory), GetXMLFileName(fileName));

        public string GetNFOFilePath(string directory, string fileName) => Path.Combine(directory, GetNFOFileName(fileName));

        public void SaveXML(string folderPath, string fileName)
        {
            string FilePath = GetXMLFilePath(folderPath, fileName);
            Helpers.AtomicFile.Write(FilePath, textWriter => new XmlSerializer(typeof(EpisodeXML)).Serialize(textWriter, this));
        }

        #endregion
    }
}
