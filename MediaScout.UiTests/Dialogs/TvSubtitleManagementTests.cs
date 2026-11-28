using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.UiTests;

// Manage Subtitles (right-click an episode or a movie file): lists the video's own subtitle files, deletes one or all after asking.
// Only files named for that video count ("<video>.srt", "<video>.en.forced.srt"); a sibling episode's subtitles and a video whose
// name merely starts the same are never listed or touched, and the video is never deleted.
[Trait("Area", "Subtitles")]
public class TvSubtitleManagementTests : TvTestBase
{
    public TvSubtitleManagementTests(AppFixture app) : base(app)
    {
    }

    private string Season => Path.Combine(App.LibraryFolder!, MultiShow, "Season 01");

    /// <summary>Gives Multi Show S01E01 two subtitles and puts a few look-alikes beside it that must not be listed.</summary>
    private void WriteSubtitles()
    {
        foreach (string name in new[] { "Multi.Show.S01E01.srt", "Multi.Show.S01E01.en.forced.srt", "Multi.Show.S01E02.srt", "Multi.Show.S01E011.srt", "Multi.Show.S01E01.txt" })
        {
            File.WriteAllText(Path.Combine(Season, name), "1\n00:00:01,000 --> 00:00:02,000\nhello\n");
        }
    }

    private Window OpenManageSubtitles()
    {
        OpenSeasons(MultiShow);
        OpenEpisodes("Season 01");
        string first = ListNames("lstEpisodes").First(n => n.Contains("S01E01", StringComparison.OrdinalIgnoreCase));
        ContextMenu(first, "Manage Subtitles...");
        return Dialog(DialogNames.ManageSubtitlesTitle);
    }

    [UiFact]
    public void ManageSubtitles_ListsOnlyThatEpisodesSubtitles_AndDeleteWaitsForASelection()
    {
        ResetLibrary();
        CreateMultiShow();
        WriteSubtitles();
        Window dialog = OpenManageSubtitles();
        try
        {
            string text = AllText(dialog);
            Assert.Contains("Multi.Show.S01E01.srt", text);
            Assert.Contains("Multi.Show.S01E01.en.forced.srt", text);
            Assert.DoesNotContain("Multi.Show.S01E02.srt", text); // another episode's
            Assert.DoesNotContain("Multi.Show.S01E011.srt", text); // a different episode whose name only starts the same
            Assert.DoesNotContain("Multi.Show.S01E01.txt", text); // not a subtitle type
            Assert.DoesNotContain("No external subtitles found", text);

            Assert.False(ById(dialog, "btnDelete")!.IsEnabled, "nothing selected yet");
            Assert.True(ById(dialog, "btnDeleteAll")!.IsEnabled);
        }
        finally
        {
            CloseIfOpen(dialog);
        }
    }

    [UiFact]
    public void DeletingOneSubtitle_AsksFirst_AndRemovesOnlyThatFile()
    {
        ResetLibrary();
        CreateMultiShow();
        WriteSubtitles();
        Window dialog = OpenManageSubtitles();
        try
        {
            SelectSubtitle(dialog, "Multi.Show.S01E01.en.forced.srt");

            int offset = App.LogText().Length;
            ById(dialog, "btnDelete")!.AsButton().Invoke();
            Window ask = Dialog(MessageCaptions.Subtitles);
            Assert.Contains("Multi.Show.S01E01.en.forced.srt", AllText(ask));
            Press(ask, "No");
            Wait(() => App.FindWindowByTitle(MessageCaptions.Subtitles, TimeSpan.FromMilliseconds(300)) is null, "the question to close");
            Assert.True(File.Exists(Path.Combine(Season, "Multi.Show.S01E01.en.forced.srt")), "No must delete nothing");

            ById(dialog, "btnDelete")!.AsButton().Invoke();
            Press(Dialog(MessageCaptions.Subtitles), "Yes");
            Wait(() => !File.Exists(Path.Combine(Season, "Multi.Show.S01E01.en.forced.srt")), "the subtitle to be deleted");

            Wait(() => !AllText(dialog).Contains("Multi.Show.S01E01.en.forced.srt", StringComparison.Ordinal), "the list to drop the deleted subtitle");
            Assert.Contains("Multi.Show.S01E01.srt", AllText(dialog)); // the other one stays listed
            Assert.True(File.Exists(Path.Combine(Season, "Multi.Show.S01E01.srt")));
            Assert.True(File.Exists(Path.Combine(Season, "Multi.Show.S01E02.srt")), "a sibling episode's subtitle is never touched");
            Assert.True(File.Exists(Path.Combine(Season, "Multi.Show.S01E01.mkv")), "the video is never touched");
            Assert.False(ById(dialog, "btnDelete")!.IsEnabled, "the selection went with the row");
            Wait(() => App.LogText()[offset..].Contains("Deleting Subtitle Multi.Show.S01E01.en.forced.srt", StringComparison.Ordinal), "the deletion to be logged");
        }
        finally
        {
            CloseIfOpen(dialog);
        }
    }

    [UiFact]
    public void DeleteAll_AsksFirst_RemovesEveryListedSubtitle_AndShowsTheEmptyList()
    {
        ResetLibrary();
        CreateMultiShow();
        WriteSubtitles();
        Window dialog = OpenManageSubtitles();
        try
        {
            ById(dialog, "btnDeleteAll")!.AsButton().Invoke();
            Window ask = Dialog(MessageCaptions.Subtitles);
            Assert.Contains("Delete all 2 subtitle file(s)", AllText(ask));
            Press(ask, "No");
            Wait(() => App.FindWindowByTitle(MessageCaptions.Subtitles, TimeSpan.FromMilliseconds(300)) is null, "the question to close");
            Assert.True(File.Exists(Path.Combine(Season, "Multi.Show.S01E01.srt")), "No must delete nothing");

            ById(dialog, "btnDeleteAll")!.AsButton().Invoke();
            Press(Dialog(MessageCaptions.Subtitles), "Yes");

            Wait(() => !File.Exists(Path.Combine(Season, "Multi.Show.S01E01.srt")) && !File.Exists(Path.Combine(Season, "Multi.Show.S01E01.en.forced.srt")), "both subtitles to be deleted");
            Wait(() => AllText(dialog).Contains("No external subtitles found", StringComparison.Ordinal), "the empty-list message");
            Assert.False(ById(dialog, "btnDeleteAll")!.IsEnabled);
            Assert.True(File.Exists(Path.Combine(Season, "Multi.Show.S01E02.srt")));
            Assert.True(File.Exists(Path.Combine(Season, "Multi.Show.S01E011.srt")));
            Assert.True(File.Exists(Path.Combine(Season, "Multi.Show.S01E01.txt")));
            Assert.True(File.Exists(Path.Combine(Season, "Multi.Show.S01E01.mkv")), "the video is never touched");
        }
        finally
        {
            CloseIfOpen(dialog);
        }
    }

    [UiFact]
    public void AnEpisodeWithNoSubtitles_ShowsTheEmptyList_AndCloseLeavesTheDialog()
    {
        ResetLibrary();
        CreateMultiShow();
        Window dialog = OpenManageSubtitles();
        try
        {
            Assert.Contains("No external subtitles found", AllText(dialog));
            Assert.False(ById(dialog, "btnDeleteAll")!.IsEnabled);
            Assert.False(ById(dialog, "btnDelete")!.IsEnabled);

            ById(dialog, "btnClose")!.AsButton().Invoke();
            Wait(() => App.FindWindowByTitle(DialogNames.ManageSubtitlesTitle, TimeSpan.FromMilliseconds(300)) is null, "the dialog to close");
        }
        finally
        {
            CloseIfOpen(dialog);
        }
    }

    /// <summary>Clicks a subtitle's file name in the dialog's grid and waits for Delete to come on.</summary>
    private static void SelectSubtitle(Window dialog, string fileName)
    {
        dialog.FindFirstDescendant(c => c.ByControlType(ControlType.Text).And(c.ByName(fileName)))!.Click();
        Wait(() => ById(dialog, "btnDelete")!.IsEnabled, $"{fileName} to be selected");
    }
}
