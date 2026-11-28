using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    // The website's subtitle language reference is a hand copy of Iso639LanguageCodes; this keeps the two in step.
    public class WebsiteLanguageTableTests
    {
        private static string FindPage()
        {
            DirectoryInfo? dir = new(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "MediaScout.slnx")))
            {
                dir = dir.Parent;
            }

            Assert.NotNull(dir);
            string page = Path.Combine(dir.FullName, "website", "src", "documentation", "subtitle-languages.njk");
            Assert.True(File.Exists(page), "Website page not found: " + page);
            return page;
        }

        private static Dictionary<string, string> ReadWebsiteTable()
        {
            MatchCollection rows = Regex.Matches(File.ReadAllText(FindPage()), @"<div class=""language-code-grid__item""><code>([^<]+)</code>\s*([^<]+?)\s*</div>");
            return rows.ToDictionary(m => m.Groups[1].Value, m => WebUtility.HtmlDecode(m.Groups[2].Value), StringComparer.OrdinalIgnoreCase);
        }

        [Fact]
        public void WebsiteTable_ListsExactlyTheCodesAndNamesTheAppKnows()
        {
            Dictionary<string, string> website = ReadWebsiteTable();

            Assert.NotEmpty(website);
            foreach ((string code, string name) in Iso639LanguageCodes.NamesByCode)
            {
                Assert.True(website.TryGetValue(code, out string? webName), $"Website table is missing '{code}' ({name}).");
                Assert.Equal(name, webName);
            }

            foreach (string code in website.Keys)
            {
                Assert.True(Iso639LanguageCodes.NamesByCode.ContainsKey(code), $"Website table lists '{code}', which the app does not know.");
            }
        }
    }
}
