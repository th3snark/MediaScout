using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Tools;
using MediaScout.Helpers;
using MediaScout.TestServices;
using Xunit;

namespace MediaScout.UiTests;

[Trait("Area", "ImageDialogs")]
public class MovieImageDialogTests : MovieTestBase
{
    public MovieImageDialogTests(AppFixture app) : base(app)
    {
    }

    private static string MovieId => "9"; // Brazil

    [UiFact]
    public void ChangePoster_OnAMovie_ListsTmdbPostersBestFirst_AndTheChosenOneIsSaved()
    {
        ResetLibrary();
        using ImageServer server = new();
        App.WriteScript(new FakeMetadataScript
        {
            MovieImages = new()
            {
                [MovieId] = [new() { Kind = "Poster", Url = server.Url("m1"), Score = 2 }, new() { Kind = "Poster", Url = server.Url("m2"), Score = 7 }, new() { Kind = "Backdrop", Url = server.Url("mb"), Score = 4 }]
            }
        });
        string folder = Path.Combine(App.MovieFolder!, TestLibrary.MoviePlain);

        SelectRow(TestLibrary.MoviePlain);
        AutomationElement image = Retry.WhileNull(() => ById(Main, "imgMoviePoster"), TimeSpan.FromSeconds(8), TimeSpan.FromMilliseconds(250)).Result!;
        image.RightClick();
        MenuItem("Change Poster...").Patterns.Invoke.Pattern.Invoke();
        Window dialog = Dialog(DialogNames.ChangePosterTitle);
        try
        {
            Wait(() => ById(dialog, "lstPosters")!.FindAllDescendants(c => c.ByControlType(ControlType.ListItem)).Length == 2, "the two posters to be listed");
            AutomationElement[] items = ById(dialog, "lstPosters")!.FindAllDescendants(c => c.ByControlType(ControlType.ListItem));
            Assert.Contains("m2.jpg", TextOf(items[0]));
            Assert.DoesNotContain("mb.jpg", AllText(dialog));

            string[] before = [.. Directory.GetFiles(folder).Select(f => f)];
            items[0].Patterns.SelectionItem.Pattern.Select();
            ById(dialog, "btnSelectPoster")!.AsButton().Invoke();
            Wait(() => Directory.GetFiles(folder, "*.jpg").Length > before.Count(f => f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)), $"the poster to be saved ({string.Join(", ", Directory.GetFiles(folder).Select(Path.GetFileName))})");
            Assert.Contains("/m2.jpg", server.Requests);
        }
        finally
        {
            CloseIfOpen(dialog);
        }
    }

    [UiFact]
    public void ChangeBackdrop_OnAMovie_ListsOnlyBackdrops()
    {
        ResetLibrary();
        using ImageServer server = new();
        App.WriteScript(new FakeMetadataScript
        {
            MovieImages = new()
            {
                [MovieId] = [new() { Kind = "Poster", Url = server.Url("m1"), Score = 2 }, new() { Kind = "Backdrop", Url = server.Url("mb"), Score = 4 }]
            }
        });

        SelectRow(TestLibrary.MoviePlain);
        AutomationElement image = Retry.WhileNull(() => ById(Main, "imgMovieBackdrop"), TimeSpan.FromSeconds(8), TimeSpan.FromMilliseconds(250)).Result!;
        image.RightClick();
        MenuItem("Change Backdrop...").Patterns.Invoke.Pattern.Invoke();
        Window dialog = Dialog(DialogNames.ChangeBackdropTitle);
        try
        {
            Wait(() => ById(dialog, "lstPosters")!.FindAllDescendants(c => c.ByControlType(ControlType.ListItem)).Length == 1, "the backdrop to be listed");
            Assert.Contains("mb.jpg", AllText(dialog));
            Assert.DoesNotContain("m1.jpg", AllText(dialog));
        }
        finally
        {
            CloseIfOpen(dialog);
        }
    }
}
