using FlaUI.Core.AutomationElements;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.UiTests;

// "Auto Select TV Show Title": on (the default) a run never stops to ask which of a show's names to use; off, Process offers the
// other names TVDB lists for the show (aliases and translated titles) and names the show after the one chosen.
[Trait("Area", "Dialogs")]
public class TvTitleChoiceTests : TvTestBase
{
    private const string ShowName = TestLibrary.Ignored; // Storyville
    private const string Alternative = "Storyville UK";

    public TvTitleChoiceTests(AppFixture app) : base(app)
    {
    }

    private void ScriptWithAlternatives() => ScriptShows(tv => tv["2"].AlternativeTitles = [Alternative, "Storyville Docs"]);

    private void WithAutoSelect(bool on, Action body)
    {
        WithSettingsTab("Metadata", "chkAutoSelectTVShowTitle", d => SetChecked(d, "chkAutoSelectTVShowTitle", on));
        try
        {
            body();
        }
        finally
        {
            WithSettingsTab("Metadata", "chkAutoSelectTVShowTitle", d => SetChecked(d, "chkAutoSelectTVShowTitle", true));
        }
    }

    [UiFact]
    public void AutoSelectOn_NeverStopsToAsk_AndKeepsTheTitleTvdbReturns()
    {
        ResetLibrary();
        ScriptWithAlternatives();

        (string log, string? dialog) = RunCommandWatching("Process", ShowName);

        Assert.Null(dialog);
        Assert.Contains(": Done", log);
        Assert.True(Directory.Exists(Path.Combine(Root, "Storyville (2003)")));
    }

    [UiFact]
    public void AutoSelectOff_OffersTheOtherNames_AndNamesTheShowAfterTheOneChosen()
    {
        ResetLibrary();
        ScriptWithAlternatives();

        WithAutoSelect(false, () =>
        {
            (_, string? dialog) = RunCommandWatching("Process", ShowName);

            Assert.NotNull(dialog);
            Window chooser = Dialog(DialogNames.SelectTVShowTitleTitle);
            Assert.Equal(DialogNames.SelectTVShowTitleId, chooser.Properties.AutomationId.ValueOrDefault);

            ById(chooser, "cboTitles")!.AsComboBox().Select(Alternative);
            ById(chooser, "btnOk")!.AsButton().Invoke();

            Wait(() => Directory.Exists(Path.Combine(Root, Alternative + " (2003)")), "the show to be named after the chosen title", 30);
        });
    }

    [UiFact]
    public void AutoSelectOff_CancellingTheChooser_KeepsTheShowsOwnTitle()
    {
        ResetLibrary();
        ScriptWithAlternatives();

        WithAutoSelect(false, () =>
        {
            RunCommandWatching("Process", ShowName);
            Window chooser = Dialog(DialogNames.SelectTVShowTitleTitle);

            ById(chooser, "btnCancel")!.AsButton().Invoke();

            Wait(() => Directory.Exists(Path.Combine(Root, "Storyville (2003)")), "the show to keep its own title", 30);
        });
    }

    [UiFact]
    public void AutoSelectOff_ButNothingElseToOffer_DoesNotStopToAsk()
    {
        ResetLibrary();
        ScriptShows();

        WithAutoSelect(false, () =>
        {
            (string log, string? dialog) = RunCommandWatching("Process", ShowName);

            Assert.Null(dialog);
            Assert.Contains(": Done", log);
        });
    }
}
