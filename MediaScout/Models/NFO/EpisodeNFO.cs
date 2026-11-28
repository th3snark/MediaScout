using System.Collections.Generic;
using System.Linq;
using System.Xml;
using System.Xml.Serialization;

//
// NFO schema modeled on the XBMC/Kodi NFO format — see README.md's ".nfo files" section for current Kodi wiki references.
//

namespace MediaScout.Models.NFO
{
    [XmlRoot("episodedetails")]
    public class EpisodeNFO
    {
        public EpisodeNFO()
        {
            Actors = [];
        }

        [XmlElement("id")]
        public string? ID { get; set; }

        // The IDs at the metadata sites, the form Kodi and Jellyfin read; the plain <id> above stays for older readers.
        // Null (not an empty list) when there are none, so no empty element is written.
        [XmlElement("uniqueid")]
        public List<UniqueIdNFO>? UniqueIds { get; set; }

        [XmlElement("title")]
        public string? Title { get; set; }

        [XmlElement("rating")]
        public string? Rating { get; set; }

        [XmlElement("season")]
        public string? Season { get; set; }

        [XmlElement("episode")]
        public string? Episode { get; set; }

        [XmlElement("plot")]
        public string? Plot { get; set; }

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

        [XmlElement("aired")]
        public string? Aired { get; set; }

        [XmlElement("actor")]
        public List<PersonNFO> Actors { get; set; }

        // Kodi's real <fileinfo><streamdetails> schema - left null unless streamdetails were actually
        // resolved, so an un-probed episode's .nfo is unchanged.
        [XmlElement("fileinfo")]
        public FileInfoNFO? FileInfo { get; set; }

        /// <summary>Brings the newer tag into line with the plain one the app's editor changes (the TVDB episode ID), and splits any older delimited value.</summary>
        public void SyncModernTags()
        {
            UniqueIds = NfoTagSync.WithUniqueId(UniqueIds, "tvdb", ID, makeDefault: true);
            (CreditsTags, DirectorTags) = (NfoValueList.Normalize(CreditsTags), NfoValueList.Normalize(DirectorTags));
        }

        public void Save(string filePath)
        {
            SyncModernTags();
            Helpers.AtomicFile.Write(filePath, textWriter => new XmlSerializer(typeof(EpisodeNFO)).Serialize(textWriter, this));
        }

        /// <summary>
        /// Saves this episode from the app's editor. When the file is a multi-episode .nfo, this replaces only its first block (the one
        /// the editor loaded) and keeps the other episodes' blocks, instead of cutting the file down to one episode.
        /// </summary>
        public void SaveKeepingOtherEpisodes(string filePath)
        {
            List<EpisodeNFO> existing = System.IO.File.Exists(filePath) ? ReadAll(filePath) : [];
            if (existing.Count > 1)
            {
                SaveAll([this, .. existing.Skip(1)], filePath);
            }
            else
            {
                Save(filePath);
            }
        }

        // Every <episodedetails> block in a file; an unreadable file gives none.
        private static List<EpisodeNFO> ReadAll(string filePath)
        {
            List<EpisodeNFO> episodes = [];
            try
            {
                XmlSerializer serializer = new(typeof(EpisodeNFO));
                using System.IO.StreamReader stream = new(filePath);
                using XmlReader reader = XmlReader.Create(stream, new XmlReaderSettings { ConformanceLevel = ConformanceLevel.Fragment, IgnoreWhitespace = true });
                reader.MoveToContent();
                while (!reader.EOF)
                {
                    if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "episodedetails")
                    {
                        episodes.Add((EpisodeNFO)serializer.Deserialize(reader)!);
                    }
                    else
                    {
                        reader.Read();
                    }
                }
            }
            catch (System.Exception ex) when (ex is System.InvalidOperationException or XmlException or System.IO.IOException)
            {
                return [];
            }

            return episodes;
        }

        /// <summary>
        /// Writes several episodes into one .nfo, one &lt;episodedetails&gt; block after another under a single XML declaration: the
        /// form Kodi documents for a video file that holds more than one episode. MediaScout reads the first block back.
        /// </summary>
        public static void SaveAll(IReadOnlyList<EpisodeNFO> episodes, string filePath)
        {
            XmlSerializer serializer = new(typeof(EpisodeNFO));
            XmlWriterSettings settings = new() { OmitXmlDeclaration = true, Indent = true };
            List<string> blocks = [];
            foreach (EpisodeNFO episode in episodes)
            {
                episode.SyncModernTags();
                using System.IO.StringWriter text = new();
                using (XmlWriter writer = XmlWriter.Create(text, settings))
                {
                    serializer.Serialize(writer, episode);
                }

                blocks.Add(text.ToString());
            }

            Helpers.AtomicFile.Write(filePath, textWriter =>
            {
                textWriter.WriteLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
                textWriter.Write(string.Join(textWriter.NewLine, blocks));
            });
        }
    }
}
