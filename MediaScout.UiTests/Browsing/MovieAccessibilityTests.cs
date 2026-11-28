using FlaUI.Core.Definitions;
using Xunit;

namespace MediaScout.UiTests;

[Trait("Area", "Accessibility")]
public class MovieAccessibilityTests : MovieTestBase
{
    public MovieAccessibilityTests(AppFixture app) : base(app)
    {
    }

    [UiFact]
    public void TheMovieAndMovieFileRows_AreAnnouncedByName()
    {
        ResetLibrary();

        string[] movies = [.. ById(Main, "movieListPanel")!.FindAllDescendants(c => c.ByControlType(ControlType.ListItem)).Select(i => i.Name ?? string.Empty)];
        Assert.NotEmpty(movies);
        Assert.All(movies, n => Assert.False(string.IsNullOrWhiteSpace(n) || n.StartsWith("MediaScout.", StringComparison.Ordinal), $"a movie row is announced as '{n}'"));
        Assert.Contains(movies, n => n.Contains(TestLibrary.MovieWithOverrides, StringComparison.OrdinalIgnoreCase));

        SelectRow(TestLibrary.MovieWithOverrides);
        Row(TestLibrary.MovieWithOverrides)!.FindAllDescendants(c => c.ByControlType(ControlType.Text)).First(t => t.Name == TestLibrary.MovieWithOverrides).DoubleClick();
        Wait(() => ById(Main, "lstMovieFiles") is not null, "the movie's files to be listed");

        string[] files = [.. ById(Main, "lstMovieFiles")!.FindAllDescendants(c => c.ByControlType(ControlType.ListItem)).Select(i => i.Name ?? string.Empty)];
        Assert.NotEmpty(files);
        Assert.All(files, n => Assert.False(string.IsNullOrWhiteSpace(n) || n.StartsWith("MediaScout.", StringComparison.Ordinal), $"a movie file row is announced as '{n}'"));
    }
}
