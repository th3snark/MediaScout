using System.Collections.Generic;
using System.Xml;
using System.Xml.Serialization;

//
// NFO schema modeled on the XBMC/Kodi NFO format — see README.md's ".nfo files" section for current Kodi wiki references.
//
namespace MediaScout.Models.NFO
{
    [XmlRoot("tvshow")]
    public class TVShowNFO
    {
        public TVShowNFO()
        {
            Actors = [];
            NamedSeasons = [];
        }

        [XmlElement("id")]
        public string? ID { get; set; }

        // The IDs at the metadata sites, the form Kodi, Plex's NFO agent and Jellyfin read; the plain <id> above stays for older readers.
        // Null (not an empty list) when there are none, so no empty element is written.
        [XmlElement("uniqueid")]
        public List<UniqueIdNFO>? UniqueIds { get; set; }

        [XmlElement("title")]
        public string? Title { get; set; }

        [XmlElement("rating")]
        public string? Rating { get; set; }

        [XmlElement("votes")]
        public string? Votes { get; set; }

        // The ratings with their source and vote count (Kodi reads them instead of the plain <rating>).
        [XmlArray("ratings")]
        [XmlArrayItem("rating")]
        public List<RatingNFO>? Ratings { get; set; }

        [XmlElement("year")]
        public string? Year { get; set; }

        [XmlElement("top250")]
        public string? Top250 { get; set; }

        [XmlElement("season")]
        public string? Season { get; set; }

        [XmlElement("episode")]
        public string? Episode { get; set; }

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

        // One <genre> per value, as the players read it; Genre is the same values as the app's delimited text.
        [XmlElement("genre")]
        public List<string> GenreTags { get; set; } = [];

        [XmlIgnore]
        public string? Genre
        {
            get => NfoValueList.ToDelimited(GenreTags);
            set => GenreTags = NfoValueList.FromDelimited(value);
        }

        [XmlElement("set")]
        public string? Set { get; set; }

        [XmlElement("premiered")]
        public string? Premiered
        {
            get { return Aired; }
            set { Aired = value; }
        }

        [XmlElement("status")]
        public string? Status { get; set; }

        [XmlElement("code")]
        public string? Code { get; set; }

        [XmlElement("aired")]
        public string? Aired { get; set; }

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

        // Kodi's per-season title: <namedseason number="1">Dead Cat Bounce</namedseason>. An empty
        // list serializes to nothing, so shows without named seasons keep the exact old file shape.
        [XmlElement("namedseason")]
        public List<NamedSeasonNFO> NamedSeasons { get; set; }

        /// <summary>Brings the newer tags into line with the plain ones the app's editor changes: the TVDB ID and the (TMDB) rating.</summary>
        public void SyncModernTags()
        {
            UniqueIds = NfoTagSync.WithUniqueId(UniqueIds, "tvdb", ID, makeDefault: true);
            Ratings = NfoTagSync.WithRating(Ratings, "themoviedb", Rating);
            (StudioTags, GenreTags, CreditsTags, DirectorTags) =
                (NfoValueList.Normalize(StudioTags), NfoValueList.Normalize(GenreTags), NfoValueList.Normalize(CreditsTags), NfoValueList.Normalize(DirectorTags));
        }

        public void Save(string filePath)
        {
            SyncModernTags();
            Helpers.AtomicFile.Write(filePath, textWriter => new XmlSerializer(typeof(TVShowNFO)).Serialize(textWriter, this));
        }
    }
}
