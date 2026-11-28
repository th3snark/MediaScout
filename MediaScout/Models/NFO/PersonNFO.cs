using System.Xml.Serialization;

namespace MediaScout.Models.NFO
{
    public class PersonNFO
    {
        [XmlElement("name")]
        public string? Name;

        [XmlElement("role")]
        public string? Role;

        [XmlElement("thumb")]
        public string? Thumb;
    }
}
