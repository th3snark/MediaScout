using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.UiTests;

[Trait("Area", "Subtitles")]
public class MovieSubtitleManagementTests : MovieTestBase
{
    public MovieSubtitleManagementTests(AppFixture app) : base(app)
    {
    }

    [UiFact]
    public void ManageSubtitles_OnAMovieFile_ListsAndDeletesItsSubtitles_NeverTheVideo()
    {
        ResetLibrary();
        string folder = Path.Combine(App.MovieFolder!, TestLibrary.MoviePlain);
        foreach (string name in new[] { "Brazil.1080p.en.srt", "Brazil.1080p.srt", "Brazil.trailer.srt" })
        {
            File.WriteAllText(Path.Combine(folder, name), "1\n00:00:01,000 --> 00:00:02,000\nhello\n");
        }

        Reload();
        SelectRow(TestLibrary.MoviePlain);
        Row(TestLibrary.MoviePlain)!.FindAllDescendants(c => c.ByControlType(ControlType.Text)).First(t => t.Name == TestLibrary.MoviePlain).DoubleClick();
        Wait(() => ById(Main, "lstMovieFiles") is not null, "the movie's files to be listed");
        ContextMenu("Brazil.1080p.mkv", "Manage Subtitles...");
        Window dialog = Dialog(DialogNames.ManageSubtitlesTitle);
        try
        {
            string text = AllText(dialog);
            Assert.Contains("Brazil.1080p.en.srt", text);
            Assert.Contains("Brazil.1080p.srt", text);
            Assert.DoesNotContain("Brazil.trailer.srt", text); // a different file of the movie folder

            dialog.FindFirstDescendant(c => c.ByControlType(ControlType.Text).And(c.ByName("Brazil.1080p.en.srt")))!.Click();
            Wait(() => ById(dialog, "btnDelete")!.IsEnabled, "the subtitle to be selected");
            ById(dialog, "btnDelete")!.AsButton().Invoke();
            Press(Dialog(MessageCaptions.Subtitles), "Yes");

            Wait(() => !File.Exists(Path.Combine(folder, "Brazil.1080p.en.srt")), "the subtitle to be deleted");
            Assert.True(File.Exists(Path.Combine(folder, "Brazil.1080p.srt")));
            Assert.True(File.Exists(Path.Combine(folder, "Brazil.trailer.srt")));
            Assert.True(File.Exists(Path.Combine(folder, "Brazil.1080p.mkv")), "the video is never touched");
        }
        finally
        {
            CloseIfOpen(dialog);
        }
    }
}
