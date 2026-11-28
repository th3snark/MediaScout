using System.Xml.Serialization;

namespace MediaScout.Models.NFO
{
    /// <summary>
    /// One <c>&lt;uniqueid type="tmdb" default="true"&gt;603&lt;/uniqueid&gt;</c> entry of a Kodi .nfo: the ID a title has at one of the
    /// metadata sites (tmdb, imdb, tvdb). Kodi, Plex's NFO agent and Jellyfin read it; the older plain &lt;id&gt; is kept beside it.
    /// </summary>
    public class UniqueIdNFO
    {
        [XmlAttribute("type")]
        public string? Type { get; set; }

        // "true" on the one ID that is the default. Left out (null) on the others, which Kodi allows.
        [XmlAttribute("default")]
        public string? Default { get; set; }

        [XmlText]
        public string? Value { get; set; }
    }
}
