using FlaUI.Core.AutomationElements;
using Xunit;

namespace MediaScout.UiTests;

[Trait("Area", "Search")]
public class MovieSearchTests : MovieTestBase
{
    public MovieSearchTests(AppFixture app) : base(app)
    {
    }

    [UiFact]
    public void TypingInTheSearchBox_NarrowsTheMovieList_AndClearingRestoresIt()
    {
        ResetLibrary();
        AutomationElement box = ById(Main, PanelId)!.FindFirstDescendant(c => c.ByAutomationId("txtSearch"))!;
        Assert.NotNull(Row(TestLibrary.MoviePlain));
        Assert.NotNull(Row(TestLibrary.MovieWithOverrides));

        box.AsTextBox().Text = "heat";
        Wait(() => Row(TestLibrary.MoviePlain) is null, "the list to narrow to the match");
        Assert.NotNull(Row(TestLibrary.MovieWithOverrides));

        box.AsTextBox().Text = string.Empty;
        Wait(() => Row(TestLibrary.MoviePlain) is not null, "the full list to come back");
    }
}
