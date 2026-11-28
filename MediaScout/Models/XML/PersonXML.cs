using System;
using System.Xml.Serialization;
using MediaScout.Helpers;

namespace MediaScout.Models.XML
{
    public class PersonXML
    {
        #region Properties

        [XmlIgnore]
        public string? ID; //Supported by TMDB only

        [XmlElement("Name")]
        public string? Name { get; set; }

        [XmlElement("Type")]
        public string? Type { get; set; }

        [XmlElement("Role")]
        public string? Role { get; set; }

        [XmlIgnore]
        public string? Thumb { get; set; }

        #endregion

        #region Public Routines

        public string GetXBMCFileName()
        {
            return String.Format("{0}.jpg", FileSystemHelper.SanitizeFileNameComponent(Name) ?? string.Empty);
        }

        public string GetXBMCDirectory()
        {
            return ".actors";
        }

        public string GetMyMoviesFileName()
        {
            return "folder.jpg";
        }

        public string GetMyMoviesDirectory()
        {
            return FileSystemHelper.SanitizeFileNameComponent(Name) ?? string.Empty;
        }

        #endregion
    }
}
