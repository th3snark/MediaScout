using System.Xml.Serialization;

namespace MediaScout.Models.NFO
{
    /// <summary>
    /// One <c>&lt;namedseason number="N"&gt;Title&lt;/namedseason&gt;</c> entry of a Kodi tvshow.nfo.
    /// </summary>
    public class NamedSeasonNFO
    {
        [XmlAttribute("number")]
        public int Number { get; set; }

        [XmlText]
        public string? Name { get; set; }
    }
}
