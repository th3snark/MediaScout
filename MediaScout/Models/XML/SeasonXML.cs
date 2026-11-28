using System.Collections.Generic;
using System.Xml.Serialization;

namespace MediaScout.Models.XML
{
    public class SeasonXML
    {
        #region Properties

        [XmlElement("ID")]
        public int ID { get; set; }

        [XmlIgnore]
        public string TVShowID { get; set; }

        public SortedList<int, EpisodeXML> Episodes { get; set; }

        /// <summary>
        /// The season's own title from TVDB (e.g. "Dead Cat Bounce"), or null when it has none worth
        /// keeping - a name that is just the generic "Season N" is deliberately not stored. Unrelated
        /// to the folder-derived name used by the GUI <c>Season</c>.
        /// </summary>
        [XmlIgnore]
        public string? Name { get; set; }

        [XmlIgnore]
        public string? Overview { get; set; }

        #endregion

        #region Construction

        public SeasonXML(int seasonNumber, string tvShowID)
        {
            ID = seasonNumber;
            TVShowID = tvShowID;
            Episodes = [];
        }

        #endregion
    }
}
