using System;
using System.IO;
using System.Xml;
using System.Xml.Serialization;
using Xunit;

namespace MediaScout.Tests
{
    // Metadata files sit beside the user's media and may come from anywhere, so the two ways the app reads XML
    // (XmlSerializer over a StreamReader, XmlDocument.Load) must never pull in a local file named by a DOCTYPE
    // or expand an entity bomb. These pin the framework defaults the app relies on.
    public class XmlReadingSafetyTests
    {
        public class Doc
        {
            public string? ID { get; set; }
        }

        private static string WriteTemp(string xml)
        {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".xml");
            File.WriteAllText(path, xml);
            return path;
        }

        private static string ExternalEntityXml(string secretPath) =>
            $"<?xml version=\"1.0\"?><!DOCTYPE d [<!ENTITY x SYSTEM \"{new Uri(secretPath).AbsoluteUri}\">]><Doc><ID>&x;</ID></Doc>";

        private const string EntityBombXml =
            "<?xml version=\"1.0\"?><!DOCTYPE d [<!ENTITY a \"aaaaaaaaaa\"><!ENTITY b \"&a;&a;&a;&a;&a;&a;&a;&a;&a;&a;\"><!ENTITY c \"&b;&b;&b;&b;&b;&b;&b;&b;&b;&b;\"><!ENTITY d \"&c;&c;&c;&c;&c;&c;&c;&c;&c;&c;\"><!ENTITY e \"&d;&d;&d;&d;&d;&d;&d;&d;&d;&d;\"><!ENTITY f \"&e;&e;&e;&e;&e;&e;&e;&e;&e;&e;\"><!ENTITY g \"&f;&f;&f;&f;&f;&f;&f;&f;&f;&f;\"><!ENTITY h \"&g;&g;&g;&g;&g;&g;&g;&g;&g;&g;\">]><Doc><ID>&h;</ID></Doc>";

        [Fact]
        public void XmlSerializer_DoesNotReadAnExternalEntity()
        {
            string secret = WriteTemp("TOP-SECRET-CONTENT");
            string xml = WriteTemp(ExternalEntityXml(secret));
            try
            {
                using StreamReader reader = new(xml);
                Doc? doc = (Doc?)new XmlSerializer(typeof(Doc)).Deserialize(reader);

                Assert.DoesNotContain("TOP-SECRET", doc?.ID ?? string.Empty);
            }
            catch (InvalidOperationException)
            {
                // Refusing the document outright is just as safe.
            }
            finally
            {
                File.Delete(secret);
                File.Delete(xml);
            }
        }

        [Fact]
        public void XmlDocument_DoesNotReadAnExternalEntity()
        {
            string secret = WriteTemp("TOP-SECRET-CONTENT");
            string xml = WriteTemp(ExternalEntityXml(secret));
            try
            {
                XmlDocument document = new();
                document.Load(xml);

                Assert.DoesNotContain("TOP-SECRET", document.DocumentElement!.InnerText);
            }
            catch (XmlException)
            {
                // Refusing the document outright is just as safe.
            }
            finally
            {
                File.Delete(secret);
                File.Delete(xml);
            }
        }

        [Fact]
        public void XmlSerializer_RejectsAnEntityExpansionBomb()
        {
            string xml = WriteTemp(EntityBombXml);
            try
            {
                using StreamReader reader = new(xml);
                Assert.Throws<InvalidOperationException>(() => new XmlSerializer(typeof(Doc)).Deserialize(reader));
            }
            finally
            {
                File.Delete(xml);
            }
        }

        [Fact]
        public void XmlDocument_RejectsAnEntityExpansionBomb()
        {
            string xml = WriteTemp(EntityBombXml);
            try
            {
                Assert.Throws<XmlException>(() => new XmlDocument().Load(xml));
            }
            finally
            {
                File.Delete(xml);
            }
        }
    }
}
