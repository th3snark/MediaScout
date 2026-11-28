using System;
using System.IO;
using System.Linq;
using MediaScout.GUITypes;
using MediaScout.Helpers;
using MediaScout.Models;
using Xunit;

namespace MediaScout.Tests
{
    // How the Seasons list recognises and numbers folders (TVShow.LoadSeasons / Season.GetNumber) with the settings
    // defaults. The test process has its own settings identity, so Properties.Settings.Default here is the defaults,
    // never the user's saved values.
    public class SeasonDetectionTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "MediaScoutSeasonDetection_" + Guid.NewGuid().ToString("N"));

        public SeasonDetectionTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }

        private (string Name, int Number)[] Listed(params string[] folders)
        {
            foreach (string folder in folders)
            {
                Directory.CreateDirectory(Path.Combine(_dir, folder));
            }

            TVShow show = new(_dir, "Show", false);
            return [.. show.SeasonCollection!.Select(s => (s.Name!, s.GetNumber())).OrderBy(t => t.Item1, StringComparer.OrdinalIgnoreCase)];
        }

        // The list order the Details grid and the Large/Small icon views show (they share SeasonCollection).
        [Fact]
        public void Seasons_AreOrderedByNumberWithSpecialsLast_NotByFolderNameText()
        {
            foreach (string folder in new[] { "Season 1 (1988)", "Season 10 (2012)", "Season 11 (2016)", "Season 2 (1988)", "Specials", "Season 3" })
            {
                Directory.CreateDirectory(Path.Combine(_dir, folder));
            }

            TVShow show = new(_dir, "Show", false);

            Assert.Equal(
                ["Season 1 (1988)", "Season 2 (1988)", "Season 3", "Season 10 (2012)", "Season 11 (2016)", "Specials"],
                show.SeasonCollection!.Select(s => s.Name!).ToArray());
        }

        // What RefreshOrAddSeason does for a season found after the list was built.
        [Theory]
        [InlineData("Season 5", 2)]
        [InlineData("Season 12", 4)]
        [InlineData("Season 1 (2020)", 1)]
        [InlineData("Season 0", 4)] // number 0 is Specials, so it sorts with them (by name before "Specials")
        public void InsertInOrder_PlacesANewSeasonByNumber_AndSpecialsStayLast(string added, int expectedIndex)
        {
            foreach (string folder in new[] { "Season 1", "Season 2", "Season 10", "Season 11", "Specials" })
            {
                Directory.CreateDirectory(Path.Combine(_dir, folder));
            }

            TVShow show = new(_dir, "Show", false);
            Directory.CreateDirectory(Path.Combine(_dir, added)); // the new season's folder appears after the list was built
            Season.InsertInOrder(show.SeasonCollection!, new Season(Path.Combine(_dir, added), added, show, false));

            Assert.Equal(added, show.SeasonCollection![expectedIndex].Name);
            Assert.Equal("Specials", show.SeasonCollection[^1].Name);
        }

        [Fact]
        public void KeywordSeasonFoldersAndSpecials_AreListedWithTheRightNumbers()
        {
            Assert.Equal(
                [("Season 04", 4), ("Season 04 (2018)", 4), ("Season 2023", 2023), ("Specials", 0)],
                Listed("Season 04", "Season 04 (2018)", "Season 2023", "Specials"));
        }

        // With the default Season Format ("{0} - Season {1}") a folder with no Season keyword is not a season folder.
        [Fact]
        public void FolderWithoutTheSeasonKeyword_IsNotListedUnderTheDefaultFormat()
        {
            Assert.Equal([("Season 04", 4)], Listed("Season 04", "2023", "Extras"));
        }

        // A title whose own Season Format is "{1}" names its folders "2023"; once the overrides apply (the sidecar's ID
        // matches the saved one) those are listed, numbered by their digits, while other folders still are not.
        [Fact]
        public void BareNumberFolder_IsListedWhenTheTitlesOverrideSeasonFormatIsJustTheNumber()
        {
            File.WriteAllText(Path.Combine(_dir, "tvshow.nfo"), "<tvshow><id>A</id><title>Show</title></tvshow>");
            TitleOverridesStore.Save(_dir, new TitleOverrides { MatchedId = "A", SeasonNameFormat = "{1}" });

            Assert.Equal([("1", 1), ("2023", 2023)], Listed("1", "2023", "Extras", "2023 Extras", "1080p"));
        }

        [Fact]
        public void BareNumberFolder_IsNotListedWhenTheOverridesBelongToAnotherMatch()
        {
            File.WriteAllText(Path.Combine(_dir, "tvshow.nfo"), "<tvshow><id>A</id><title>Show</title></tvshow>");
            TitleOverridesStore.Save(_dir, new TitleOverrides { MatchedId = "OTHER", SeasonNameFormat = "{1}" });

            Assert.Empty(Listed("1", "2023"));
        }

        [Theory]
        [InlineData("{1}", 0, "2023", true)]
        [InlineData("{1}", 0, "2023 Extras", false)]
        [InlineData("{1}", 0, "1080p", false)]
        [InlineData("{1}", 0, "Extras", false)]
        [InlineData("S{1}", 0, "S4", true)]
        [InlineData("S{1}", 0, "s04", true)]
        [InlineData("S{1}", 0, "4", false)]
        [InlineData("{1}", 2, "03", true)]
        [InlineData("{1}", 2, "3", false)]
        [InlineData("{0} - Season {1} ({2})", 0, "The Bridge - Season 2 (2013)", true)]
        [InlineData("{0} - Season {1} ({2})", 0, "The Bridge - Season 2 ()", true)]
        public void SeasonFormatDetectionRegex_MatchesTheFormatsShape(string format, int padding, string folder, bool expected)
        {
            Assert.Equal(expected, FileSystemHelper.BuildSeasonFolderDetectionRegex(format, padding)!.IsMatch(folder));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("{0} Extras")]
        public void SeasonFormatDetectionRegex_IsNullWhenTheFormatHasNoSeasonNumber(string format)
        {
            Assert.Null(FileSystemHelper.BuildSeasonFolderDetectionRegex(format, 0));
        }

        // A Specials folder named under another Special Format (a year range, the show's name) is still the Specials folder: the
        // Specials keyword is a word of its own in it and its only numbers are years.
        [Fact]
        public void SpecialsFolderNamedUnderAnotherFormat_IsListedAsSpecials()
        {
            Assert.Equal(
                [("Green Wing - Specials", 0), ("Season 01", 1), ("Specials (2005-2023)", 0)], // Listed sorts by name
                Listed("Season 01", "Specials (2005-2023)", "Green Wing - Specials"));
        }

        [Theory]
        [InlineData("Green Wing - Specials", true)]
        [InlineData("Green Wing (2004) - Specials", true)]
        [InlineData("Green Wing (2004-2007) - SPECIALS", true)]
        [InlineData("Christmas Special", true)]
        [InlineData("Special Ops 01", false)] // a number that is not a year: a season
        [InlineData("Specialists", false)] // the keyword inside a longer word
        [InlineData("Extras", false)]
        public void HasSpecialsKeyword_NeedsTheKeywordAsAWord_AndNoNumberButAYear(string folder, bool expected)
        {
            Assert.Equal(expected, FileSystemHelper.HasSpecialsKeyword(folder, "Special|Specials"));
        }
    }
}
