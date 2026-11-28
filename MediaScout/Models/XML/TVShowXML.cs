using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Serialization;

namespace MediaScout.Models.XML
{
    [XmlRoot("Series")]
    public class TVShowXML
    {
        #region Properties

        [XmlElement("id")]
        public string? ID { get; set; }

        [XmlElement("SeriesName")]
        public string? SeriesName { get; set; }

        [XmlElement("Overview")]
        public string? Overview { get; set; }

        [XmlElement("Status")]
        public string? Status { get; set; }

        [XmlElement("FirstAired")]
        public string? FirstAired { get; set; }

        [XmlElement("SeriesID")]
        public string? SeriesID { get; set; }

        [XmlElement("IMDB_ID")]
        public string? IMDBID { get; set; }

        [XmlElement("ContentRating")]
        public string? ContentRating { get; set; }

        [XmlElement("Network")]
        public string? Network { get; set; }

        [XmlElement("Genre")]
        public string? Genre { get; set; }

        [XmlElement("Actors")]
        public string? Actors { get; set; }

        [XmlElement("Language")]
        public string? Language { get; set; }

        [XmlElement("Rating")]
        public string? Rating { get; set; }

        [XmlElement("RatingCount")]
        public string? RatingCount { get; set; }

        [XmlElement("Runtime")]
        public string? RunTime { get; set; }

        [XmlElement("zap2it_id")]
        public string? Zap2ItID { get; set; }

        [XmlArray("Persons")]
        [XmlArrayItem("Person")]
        public List<PersonXML> Persons { get; set; }

        [XmlIgnore]
        public bool LoadedFromCache { get; set; }

        [XmlIgnore]
        public string? LastUpdated { get; set; }

        [XmlIgnore]
        public string? NetworkID { get; set; }

        [XmlIgnore]
        public string? Year { get; set; }

        [XmlIgnore]
        public string? TagLine { get; set; }

        [XmlIgnore]
        public string? PosterThumb { get; set; }

        [XmlIgnore]
        public string? BannerThumb { get; set; }

        [XmlIgnore]
        public string? FanArtThumb { get; set; }

        [XmlIgnore]
        public IEnumerable<string> Aliases { get; set; } = Array.Empty<string>();

        /// <summary>The other names the show is known by (aliases and translated titles), without the title itself; offered by the title chooser.</summary>
        [XmlIgnore]
        public List<string> AlternativeTitles { get; set; } = [];

        [XmlIgnore]
        public string? Title
        {
            get { return SeriesName; }
            set { SeriesName = value; }
        }

        [XmlIgnore]
        public string? Description
        {
            get { return Overview; }
            set { Overview = value; }
        }

        [XmlIgnore]
        public SortedList<Int32, SeasonXML> Seasons { get; set; }

        #endregion

        #region Construction

        public TVShowXML()
        {
            Persons = [];
            Seasons = [];
        }

        #endregion

        #region Public Routines

        public string GetXMLFileName()
        {
            return "series.xml";
        }

        public string GetNFOFileName()
        {
            return "tvshow.nfo";
        }

        public string GetXMLFilePath(string directory)
        {
            return Path.Combine(directory, GetXMLFileName());
        }

        public String GetNFOFilePath(string directory)
        {
            return Path.Combine(directory, GetNFOFileName());
        }

        public void SaveXML(string folderPath)
        {
            string filePath = Path.Combine(folderPath, GetXMLFileName());
            Helpers.AtomicFile.Write(filePath, textWriter => new XmlSerializer(typeof(TVShowXML)).Serialize(textWriter, this));
        }

        #endregion
    }
}
