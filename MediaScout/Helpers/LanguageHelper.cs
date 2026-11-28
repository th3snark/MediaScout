using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Resources;
using System.Xml;
using MediaScout.MetadataService.TVDB.v4;
using MediaScout.MetadataMapping;

namespace MediaScout.Helpers
{
    /// <summary>
    /// Resolves the user's Settings &gt; Language preference into the code formats each metadata
    /// service expects: TMDB's 2-letter ISO 639-1 codes (as stored in languages.xml) and TVDB v4's
    /// 3-letter codes (resolved live against TVDB's own /v4/languages list, since languages.xml only
    /// stores 2-letter codes).
    /// </summary>
    public static class LanguageHelper
    {
        public const string DefaultLanguageAbbreviation = "en";

        // TVDB's own /v4/languages list is effectively static reference data, so it's memoized for
        // the process lifetime rather than re-fetched on every call.
        private static Dictionary<string, string>? _tvdbLanguageCodesByShortCode;

        /// <summary>
        /// Resolves the currently selected Settings &gt; Language into TMDB's 2-letter format,
        /// re-read fresh from Properties.Settings.Default every call so a Settings change takes
        /// effect immediately, with no app restart required.
        /// </summary>
        public static string GetLanguageAbbreviation()
        {
            try
            {
                XmlNodeList? languageNodes = LoadLanguageNodes();
                int index = Properties.Settings.Default.Language;
                if (languageNodes != null && index >= 0 && index < languageNodes.Count)
                {
                    string? abbreviation = languageNodes[index]!.SelectSingleNode("abbreviation")?.InnerText;
                    if (!string.IsNullOrEmpty(abbreviation))
                    {
                        return abbreviation;
                    }
                }
            }
            catch
            {
                // Fall through to the English default below - a broken/missing languages.xml or an
                // out-of-range setting should never leave requests going out with no language at all.
            }

            return DefaultLanguageAbbreviation;
        }

        // Settings > Language stores a positional index into languages.xml's Language/name nodes -
        // the same index SettingsGeneralPanel's lstLanguages ComboBox uses (ItemsSource XPath
        // "/Languages/Language/name", SelectedIndex bound straight to the setting). These two
        // methods let a Preset store/restore the human-readable name instead of that raw index -
        // see PresetHelper.

        /// <summary>Returns the display name at the given languages.xml index, or null if out of range.</summary>
        public static string? GetLanguageName(int index)
        {
            try
            {
                XmlNodeList? nameNodes = LoadLanguageNameNodes();
                if (nameNodes != null && index >= 0 && index < nameNodes.Count)
                {
                    return nameNodes[index]!.InnerText;
                }
            }
            catch
            {
                // fall through to null below
            }

            return null;
        }

        /// <summary>Returns the languages.xml index of the given display name, or null if not found.</summary>
        public static int? GetLanguageIndex(string? name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }

            try
            {
                XmlNodeList? nameNodes = LoadLanguageNameNodes();
                if (nameNodes != null)
                {
                    for (int i = 0; i < nameNodes.Count; i++)
                    {
                        if (string.Equals(nameNodes[i]!.InnerText, name, StringComparison.OrdinalIgnoreCase))
                        {
                            return i;
                        }
                    }
                }
            }
            catch
            {
                // fall through to null below
            }

            return null;
        }

        private static XmlNodeList? LoadLanguageNodes()
        {
            return LoadLanguagesDocument().SelectNodes("/Languages/Language");
        }

        private static XmlNodeList? LoadLanguageNameNodes()
        {
            return LoadLanguagesDocument().SelectNodes("/Languages/Language/name");
        }

        private static XmlDocument LoadLanguagesDocument()
        {
            StreamResourceInfo languagesResource = Application.GetResourceStream(new Uri("/MediaScout;component/Resources/Asset/languages.xml", UriKind.Relative));
            XmlDocument languagesDocument = new();
            languagesDocument.Load(languagesResource.Stream);
            return languagesDocument;
        }

        /// <summary>
        /// Resolves a 2-letter (ISO 639-1) code to TVDB v4's 3-letter code, via TVDB's own
        /// authoritative /v4/languages list. Falls back to TVDB's own default ("eng") when the code
        /// isn't found or the list can't be fetched.
        /// </summary>
        public static async Task<string> ResolveTvdbLanguageCodeAsync(ITVDBMetadataService tvdbService, string? twoLetterCode, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrEmpty(twoLetterCode))
            {
                return TvdbMappingExtensions.TvdbDefaultLanguage;
            }

            try
            {
                if (_tvdbLanguageCodesByShortCode == null)
                {
                    var languages = await tvdbService.GetLanguagesAsync(cancellationToken);
                    _tvdbLanguageCodesByShortCode = languages
                       .Where(l => !string.IsNullOrEmpty(l.ShortCode) && !string.IsNullOrEmpty(l.Id))
                       .GroupBy(l => l.ShortCode!, StringComparer.OrdinalIgnoreCase)
                       .ToDictionary(g => g.Key, g => g.First().Id!, StringComparer.OrdinalIgnoreCase);
                }

                if (_tvdbLanguageCodesByShortCode.TryGetValue(twoLetterCode, out string? tvdbCode))
                {
                    return tvdbCode;
                }
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                // Fall through to TVDB's own default below - an unreachable /v4/languages list
                // shouldn't block fetching show data, just localizing it.
            }

            return TvdbMappingExtensions.TvdbDefaultLanguage;
        }
    }
}
