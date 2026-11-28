using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using System.Xml.Serialization;

//Serialization modeled on Media Browser's saver code — see README.md's "Metadata files MediaScout writes" section for the current Jellyfin-side reference.

namespace MediaScout.Models.XML
{
    [XmlRoot("Title")]
    public class MovieXML
    {
        #region Properties

        [XmlElement("TMDbId")]
        public string? ID { get; set; }

        [XmlElement("IMDB")]
        public string? IMDBID { get; set; }

        [XmlElement("LocalTitle")]
        public string? OriginalTitle { get; set; }

        [XmlIgnore]
        public string? Title
        {
            get { return OriginalTitle; }
            set { OriginalTitle = value; }
        }

        [XmlElement("SortTitle")]
        public string? SortTitle { get; set; }

        [XmlElement("Overview")]
        public string? Overview { get; set; }

        [XmlElement("ProductionYear")]
        public string? Year { get; set; }

        [XmlElement("RunningTime")]
        public string? RunTime { get; set; }

        [XmlElement("MPAARating")]
        public string? MPAA { get; set; }

        [XmlArray("TagLines")]
        [XmlArrayItem("TagLine")]
        public List<string> TagLines { get; set; }

        [XmlElement("Rating")]
        public string? Rating { get; set; }

        [XmlElement("VoteCount")]
        public string? RatingCount { get; set; }

        [XmlElement("Budget")]
        public string? Budget { get; set; }

        [XmlElement("Revenue")]
        public string? Revenue { get; set; }

        [XmlElement("PremiereDate")]
        public string? ReleaseDate { get; set; }

        [XmlElement("Website")]
        public string? HomePage { get; set; }

        [XmlArray("Persons")]
        [XmlArrayItem("Person")]
        public List<PersonXML> Persons { get; set; }

        [XmlArray("Genres")]
        [XmlArrayItem("Genre")]
        public List<GenreXML> Genres { get; set; }

        [XmlArray("Studios")]
        [XmlArrayItem("Studio")]
        public List<StudioXML> Studios { get; set; }

        // Left null for un-probed movies - XmlSerializer omits a null reference element entirely, so
        // existing mymovies.xml files round-trip unchanged until reprocessed. See VideoTechInfoHelper.
        [XmlElement("StreamDetails")]
        public StreamDetailsXML? StreamDetails { get; set; }

        [XmlIgnore]
        public bool LoadedFromCache { get; set; }

        [XmlIgnore]
        public List<string> AlternativeTitles { get; set; }

        [XmlIgnore]
        public string? Status { get; set; }

        [XmlIgnore]
        public string? Adult { get; set; }

        [XmlIgnore]
        public string? Popularity { get; set; }

        [XmlIgnore]
        public string? PosterThumb { get; set; }

        [XmlIgnore]
        public string? PosterPath { get; set; }

        [XmlIgnore]
        public string? BackdropPath { get; set; }

        #endregion

        #region Construction

        public MovieXML()
        {
            Persons = [];
            Genres = [];
            Studios = [];

            TagLines = [];
            AlternativeTitles = [];
        }

        #endregion

        #region Public Routines

        public string GetXBMCThumbFileName(string fileName)
        {
            return String.Format("{0}.tbn", fileName);
        }

        public string GetXBMCThumbFilePath(string directory, string fileName)
        {
            return Path.Combine(directory, GetXBMCThumbFileName(fileName));
        }

        public string GetXBMCBackdropFileName(string fileName)
        {
            return String.Format("{0}_fanart.jpg", fileName);
        }

        public string GetXBMCBackdropFilePath(string directory, string fileName)
        {
            return Path.Combine(directory, GetXBMCBackdropFileName(fileName));
        }

        public string GetXMLFileName()
        {
            return "mymovies.xml";
        }

        public string GetNFOFileName()
        {
            return "movie.nfo";
        }

        public string GetXMLFilePath(string directory)
        {
            return Path.Combine(directory, GetXMLFileName());
        }

        public string GetNFOFilePath(string directory)
        {
            return Path.Combine(directory, GetNFOFileName());
        }

        public void SaveXML(string folderPath)
        {
            string fileName = GetXMLFilePath(folderPath); ;
            Helpers.AtomicFile.Write(fileName, textWriter => new XmlSerializer(typeof(MovieXML)).Serialize(textWriter, this));
        }

        #endregion
    }
}
