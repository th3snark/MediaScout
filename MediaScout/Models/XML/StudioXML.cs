using System.Xml.Serialization;

namespace MediaScout.Models.XML
{
    public class StudioXML
    {
        #region Properties

        [XmlText]
        public string? Name { get; set; }

        #endregion
    }
}
