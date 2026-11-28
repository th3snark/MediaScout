using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using Xunit;

namespace MediaScout.UiTests;

// What assistive technology (and UI automation) reads for each row. A row whose data object has no ToString() is announced as its
// type name ("MediaScout.GUITypes.TVShow"), which tells a screen-reader user nothing.
[Trait("Area", "Accessibility")]
public class TvAccessibilityTests : TvTestBase
{
    public TvAccessibilityTests(AppFixture app) : base(app)
    {
    }

    private static string[] RowNames(AutomationElement list) =>
        [.. list.FindAllDescendants(c => c.ByControlType(ControlType.ListItem)).Select(i => i.Name ?? string.Empty)];

    private static void AssertReadable(string[] names, params string[] expected)
    {
        Assert.NotEmpty(names);
        Assert.All(names, n => Assert.False(string.IsNullOrWhiteSpace(n) || n.StartsWith("MediaScout.", StringComparison.Ordinal), $"a row is announced as '{n}'"));
        foreach (string name in expected)
        {
            Assert.Contains(names, n => n.Contains(name, StringComparison.OrdinalIgnoreCase));
        }
    }

    [UiFact]
    public void TheShowSeasonAndEpisodeRows_AreAnnouncedByName()
    {
        ResetLibrary();
        ScriptMultiShow();
        CreateMultiShow();

        AssertReadable(RowNames(ById(Main, "tvShowListPanel")!), TestLibrary.WithOverrides, TestLibrary.Plain, MultiShow);

        OpenSeasons(MultiShow);
        AssertReadable(RowNames(ById(Main, "lstSeasons")!), "Season 01", "Season 02");

        OpenEpisodes("Season 01");
        AssertReadable(RowNames(ById(Main, "lstEpisodes")!), "S01E01", "S01E02");
    }
}
