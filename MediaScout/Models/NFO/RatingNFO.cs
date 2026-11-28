using System.Xml.Serialization;

namespace MediaScout.Models.NFO
{
    /// <summary>
    /// One <c>&lt;rating name="themoviedb" max="10" default="true"&gt;&lt;value&gt;8.2&lt;/value&gt;&lt;votes&gt;25000&lt;/votes&gt;&lt;/rating&gt;</c>
    /// inside the &lt;ratings&gt; block of a Kodi .nfo. Plex's NFO agent reads a movie's rating from here, not from the older plain &lt;rating&gt;.
    /// </summary>
    public class RatingNFO
    {
        // Where the rating comes from: themoviedb, imdb, ...
        [XmlAttribute("name")]
        public string? Name { get; set; }

        [XmlAttribute("max")]
        public string? Max { get; set; }

        // "true" on the one rating that is the default; left out on the others.
        [XmlAttribute("default")]
        public string? Default { get; set; }

        [XmlElement("value")]
        public string? Value { get; set; }

        [XmlElement("votes")]
        public string? Votes { get; set; }
    }
}
