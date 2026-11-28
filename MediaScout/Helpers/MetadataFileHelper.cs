using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Serialization;

namespace MediaScout.Helpers
{
    public static class MetadataFileHelper
    {
        /// <summary>
        /// True when an existing metadata file's stored ID differs from a freshly-fetched match's
        /// ID - i.e. this reprocess landed on a genuinely different match, so the file must be
        /// overwritten even though the caller's "skip if already exists" behavior would otherwise
        /// leave a stale Title/date on disk. Returns false (never force an overwrite) when the file
        /// doesn't exist, is unreadable, or has no stored ID - callers already have their own
        /// !File.Exists() branch for the first two, and an ID-less file predates this check.
        /// </summary>
        /// <summary>
        /// True when both metadata files exist and the NFO was written strictly later than the XML. Metadata is saved only in
        /// the formats currently enabled, so a file left by a format that has since been switched off keeps its old match; loading
        /// the newer file shows what the last Process wrote instead of that leftover. A tie (both formats written in one run), a
        /// missing file or an unreadable timestamp is false, which keeps the XML-first order.
        /// </summary>
        public static bool NfoIsNewer(string? xmlPath, string? nfoPath)
        {
            try
            {
                return !string.IsNullOrEmpty(xmlPath) && !string.IsNullOrEmpty(nfoPath) && File.Exists(xmlPath) && File.Exists(nfoPath)
                    && File.GetLastWriteTimeUtc(nfoPath) > File.GetLastWriteTimeUtc(xmlPath);
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>
        /// Reads a metadata file into a T and hands it to <paramref name="apply"/>. Returns false when the file is not there,
        /// or when reading it or applying it fails; a failure is reported as a warning rather than thrown, so one bad file
        /// never stops a library from loading.
        /// </summary>
        public static bool TryLoad<T>(string? path, Action<T> apply) where T : class
        {
            if (!File.Exists(path))
            {
                return false;
            }

            try
            {
                apply(ReadFile<T>(path!));
                return true;
            }
            catch (Exception ex)
            {
                MetadataLoadWarning.Report(path, ex);
                return false;
            }
        }

        /// <summary>
        /// Loads whichever of a title's two metadata files was written last, falling back to the other when it cannot be loaded.
        /// Returns whether either loaded. See <see cref="NfoIsNewer"/> for why the newer one wins.
        /// </summary>
        public static bool LoadNewestFirst(string? xmlPath, string? nfoPath, Func<bool> loadXml, Func<bool> loadNfo)
        {
            bool nfoFirst = NfoIsNewer(xmlPath, nfoPath);
            return (nfoFirst ? loadNfo() : loadXml()) || (nfoFirst ? loadXml() : loadNfo());
        }

        /// <summary>
        /// Sets the text of a top-level element of an XML file, adding the element when it is missing. A file that is not there
        /// is left alone.
        /// </summary>
        public static void SetElementText(string? path, string elementName, string? text)
        {
            if (!File.Exists(path))
            {
                return;
            }

            XmlDocument document = new();
            document.Load(path);
            XmlNode root = document.DocumentElement!;
            XmlNode element = root.SelectSingleNode(elementName) ?? root.AppendChild(document.CreateElement(elementName))!;
            element.InnerText = text!;
            document.Save(path);
        }

        /// <summary>
        /// The match ID saved for a title, read from its XML file and else its NFO file (the order loading uses), without
        /// loading anything or reporting a problem. A file that cannot be read means the ID is unknown (null); the NFO is not
        /// tried after an unreadable XML.
        /// </summary>
        public static string? PeekSavedId<TXml, TNfo>(string? xmlPath, string? nfoPath, Func<TXml, string?> xmlId, Func<TNfo, string?> nfoId)
            where TXml : class
            where TNfo : class
        {
            try
            {
                string? id = File.Exists(xmlPath) ? xmlId(ReadFile<TXml>(xmlPath!)) : null;
                if (!string.IsNullOrEmpty(id))
                {
                    return id;
                }

                return File.Exists(nfoPath) ? nfoId(ReadFile<TNfo>(nfoPath!)) : null;
            }
            catch (Exception)
            {
                // Unreadable metadata: the match is unknown. Loading reports the problem when the title is selected.
                return null;
            }
        }

        /// <summary>
        /// The genre names saved for a title, read from whichever of its two metadata files was written last (the other when that
        /// has none), without loading anything or reporting a problem. A file that cannot be read gives no genres.
        /// </summary>
        public static IReadOnlyList<string> PeekGenres<TXml, TNfo>(string? xmlPath, string? nfoPath, Func<TXml, IEnumerable<string?>> xmlGenres, Func<TNfo, IEnumerable<string?>> nfoGenres)
            where TXml : class
            where TNfo : class
        {
            List<string> Names(IEnumerable<string?> names) => [.. names.Where(name => !string.IsNullOrWhiteSpace(name)).Select(name => name!)];

            List<string> FromXml() => File.Exists(xmlPath) ? Names(xmlGenres(ReadFile<TXml>(xmlPath!))) : [];
            List<string> FromNfo() => File.Exists(nfoPath) ? Names(nfoGenres(ReadFile<TNfo>(nfoPath!))) : [];

            try
            {
                bool nfoFirst = NfoIsNewer(xmlPath, nfoPath);
                List<string> genres = nfoFirst ? FromNfo() : FromXml();
                return genres.Count > 0 ? genres : nfoFirst ? FromXml() : FromNfo();
            }
            catch (Exception)
            {
                // Unreadable metadata: no genres to search by. Loading reports the problem when the title is selected.
                return [];
            }
        }

        // Reads the file's first top-level element into a T. A multi-episode .nfo holds one <episodedetails> block per episode, which
        // is not a single XML document, so the file is read as a fragment and only the first block (the file's first episode) is taken.
        private static T ReadFile<T>(string path) where T : class
        {
            using StreamReader stream = new(path);
            using XmlReader reader = XmlReader.Create(stream, new XmlReaderSettings { ConformanceLevel = ConformanceLevel.Fragment });
            reader.MoveToContent();
            return (T)new XmlSerializer(typeof(T)).Deserialize(reader)!;
        }

        public static bool ExistingMatchDiffers<T>(string filePath, string? newId, Func<T, string?> idSelector) where T : class
        {
            if (!File.Exists(filePath))
            {
                return false;
            }

            try
            {
                string? existingId = idSelector(ReadFile<T>(filePath));
                return !string.IsNullOrEmpty(existingId) && existingId != newId;
            }
            catch
            {
                return false;
            }
        }
    }
}
