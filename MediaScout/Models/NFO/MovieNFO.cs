using System.Collections.Generic;
using System.Xml;
using System.Xml.Serialization;

namespace MediaScout.Models.NFO
{
    [XmlRoot("movie")]
    public class MovieNFO
    {
        public MovieNFO()
        {
            Actors = [];
        }

        [XmlElement("id")]
        public string? ID { get; set; }

        // The IDs at the metadata sites, the form Kodi, Plex's NFO agent and Jellyfin read; the plain <id> above stays for older readers.
        // Null (not an empty list) when there are none, so no empty element is written.
        [XmlElement("uniqueid")]
        public List<UniqueIdNFO>? UniqueIds { get; set; }

        [XmlElement("title")]
        public string? Title { get; set; }

        [XmlElement("set")]
        public string? Set { get; set; }

        [XmlElement("rating")]
        public string? Rating { get; set; }

        [XmlElement("year")]
        public string? Year { get; set; }

        // The full release date (yyyy-mm-dd). Kodi 20 and Plex's NFO agent use it instead of <year>, which stays for older readers.
        [XmlElement("premiered")]
        public string? Premiered { get; set; }

        [XmlElement("top250")]
        public string? Top250 { get; set; }

        [XmlElement("votes")]
        public string? Votes { get; set; }

        // The ratings with their source and vote count, which Plex's NFO agent reads instead of the plain <rating>.
        [XmlArray("ratings")]
        [XmlArrayItem("rating")]
        public List<RatingNFO>? Ratings { get; set; }

        [XmlElement("outline")]
        public string? Outline { get; set; }

        [XmlElement("plot")]
        public string? Plot { get; set; }

        [XmlElement("tagline")]
        public string? TagLine { get; set; }

        [XmlElement("runtime")]
        public string? RunTime { get; set; }

        [XmlElement("mpaa")]
        public string? MPAA { get; set; }

        // One <studio> per value, as the players read it; Studio is the same values as the app's delimited text.
        [XmlElement("studio")]
        public List<string> StudioTags { get; set; } = [];

        [XmlIgnore]
        public string? Studio
        {
            get => NfoValueList.ToDelimited(StudioTags);
            set => StudioTags = NfoValueList.FromDelimited(value);
        }

        [XmlElement("trailer")]
        public string? Trailer { get; set; }

        // One <genre> per value, as the players read it; Genre is the same values as the app's delimited text.
        [XmlElement("genre")]
        public List<string> GenreTags { get; set; } = [];

        [XmlIgnore]
        public string? Genre
        {
            get => NfoValueList.ToDelimited(GenreTags);
            set => GenreTags = NfoValueList.FromDelimited(value);
        }

        // One <credits> per value, as the players read it; Credits is the same values as the app's delimited text.
        [XmlElement("credits")]
        public List<string> CreditsTags { get; set; } = [];

        [XmlIgnore]
        public string? Credits
        {
            get => NfoValueList.ToDelimited(CreditsTags);
            set => CreditsTags = NfoValueList.FromDelimited(value);
        }

        // One <director> per value, as the players read it; Director is the same values as the app's delimited text.
        [XmlElement("director")]
        public List<string> DirectorTags { get; set; } = [];

        [XmlIgnore]
        public string? Director
        {
            get => NfoValueList.ToDelimited(DirectorTags);
            set => DirectorTags = NfoValueList.FromDelimited(value);
        }

        [XmlElement("actor")]
        public List<PersonNFO> Actors { get; set; }

        // Kodi's real <fileinfo><streamdetails> schema - left null unless streamdetails were actually
        // resolved, so an un-probed movie's movie.nfo is unchanged.
        [XmlElement("fileinfo")]
        public FileInfoNFO? FileInfo { get; set; }

        /// <summary>
        /// Brings the newer tags into line with the plain ones the app's editor changes: the TMDB ID and rating, and a release date
        /// that no longer agrees with the year (dropped, so readers fall back to the year the user typed).
        /// </summary>
        public void SyncModernTags()
        {
            UniqueIds = NfoTagSync.WithUniqueId(UniqueIds, "tmdb", ID, makeDefault: true);
            Ratings = NfoTagSync.WithRating(Ratings, "themoviedb", Rating);
            (StudioTags, GenreTags, CreditsTags, DirectorTags) =
                (NfoValueList.Normalize(StudioTags), NfoValueList.Normalize(GenreTags), NfoValueList.Normalize(CreditsTags), NfoValueList.Normalize(DirectorTags));
            if (!string.IsNullOrEmpty(Premiered) && !string.IsNullOrEmpty(Year) && !Premiered.StartsWith(Year, System.StringComparison.Ordinal))
            {
                Premiered = null;
            }
        }

        public void Save(string filePath)
        {
            SyncModernTags();
            Helpers.AtomicFile.Write(filePath, textWriter => new XmlSerializer(typeof(MovieNFO)).Serialize(textWriter, this));
        }
    }
}
