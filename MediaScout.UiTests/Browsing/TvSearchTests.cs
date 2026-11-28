using FlaUI.Core.AutomationElements;
using Xunit;

namespace MediaScout.UiTests;

[Trait("Area", "Search")]
public class TvSearchTests : TvTestBase
{
    public TvSearchTests(AppFixture app) : base(app)
    {
    }

    protected AutomationElement SearchBox() =>
        ById(Main, PanelId)!.FindFirstDescendant(c => c.ByAutomationId("txtSearch")) ?? throw new InvalidOperationException("No search box");

    protected void Search(string text)
    {
        SearchBox().AsTextBox().Text = text;
    }

    protected virtual string Other => TestLibrary.Plain;

    protected virtual string Hit => TestLibrary.WithOverrides;

    [UiFact]
    public void TypingInTheSearchBox_NarrowsTheList_IgnoringCase_AndClearingRestoresIt()
    {
        ResetLibrary();
        Assert.NotNull(Row(Hit));
        Assert.NotNull(Row(Other));

        Search(Hit[..4].ToLowerInvariant());
        Wait(() => Row(Other) is null, "the list to narrow to the match");
        Assert.NotNull(Row(Hit));

        Search(string.Empty);
        Wait(() => Row(Other) is not null, "the full list to come back");
        Assert.NotNull(Row(Hit));
    }

    [UiFact]
    public void ASearchThatMatchesNothing_EmptiesTheList_AndANewSearchFillsItAgain()
    {
        ResetLibrary();
        Search("zzzz-nothing-is-called-this");
        Wait(() => Row(Hit) is null && Row(Other) is null, "the list to empty");

        Search(Other[..4]);
        Wait(() => Row(Other) is not null, "the matching title to return");
        Assert.Null(Row(Hit));
        Search(string.Empty);
        Wait(() => Row(Hit) is not null, "the full list to come back");
    }
}
