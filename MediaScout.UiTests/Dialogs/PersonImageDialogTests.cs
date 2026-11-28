using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Tools;
using MediaScout.Helpers;
using MediaScout.TestServices;
using Xunit;

namespace MediaScout.UiTests;

[Trait("Area", "ImageDialogs")]
public class PersonImageDialogTests : MovieTestBase
{
    public PersonImageDialogTests(AppFixture app) : base(app)
    {
    }

    private string Folder => Path.Combine(App.MovieFolder!, TestLibrary.MoviePlain);

    /// <summary>Gives Brazil a cast of one, reloads, and opens the Change Image dialog from that cast member's right-click menu.</summary>
    private Window OpenChangeImage(ImageServer server, params string[] photos)
    {
        File.WriteAllText(Path.Combine(Folder, "movie.nfo"),
            "<?xml version=\"1.0\" encoding=\"utf-8\"?><movie><id>9</id><title>Brazil</title><actor><name>Jane Actor</name><role>Sam</role></actor></movie>");
        App.WriteScript(new FakeMetadataScript { People = new() { ["Jane Actor"] = new() { Id = 501, Photos = [.. photos.Select(server.Url)] } } });
        Reload();
        SelectRow(TestLibrary.MoviePlain);
        Wait(() => ById(Main, "tbMovieActors") is not null, "the movie's tabs to appear");
        ById(Main, "tbMovieActors")!.Click();
        AutomationElement member = Retry.WhileNull(() => ById(Main, "lstMovieActors")?.FindFirstDescendant(c => c.ByControlType(ControlType.ListItem)), TimeSpan.FromSeconds(8), TimeSpan.FromMilliseconds(250)).Result
            ?? throw new InvalidOperationException($"No cast member shown. Screenshot: {App.Screenshot("cast-missing")}");
        // Right-click the photo at the left of the row: the name and role beside it are text boxes with their own copy / paste menu.
        System.Drawing.Rectangle box = member.BoundingRectangle;
        FlaUI.Core.Input.Mouse.RightClick(new System.Drawing.Point(box.Left + 40, box.Top + 40));
        MenuItem("Change Image...").Patterns.Invoke.Pattern.Invoke();
        return Dialog(DialogNames.ChangePersonImageTitle);
    }

    [UiFact]
    public void ChangeImage_OnACastMember_ListsTheirPhotos_AndTheChosenOneIsDownloaded()
    {
        ResetLibrary();
        using ImageServer server = new();
        WithKodiMetadata(() =>
        {
            Window dialog = OpenChangeImage(server, "a1", "a2");
            try
            {
                AutomationElement[] Items() => ById(dialog, "lstPosters")!.FindAllDescendants(c => c.ByControlType(ControlType.ListItem));
                Wait(() => Items().Length == 2, "the two photos to be listed");
                Assert.Contains("a1.jpg", TextOf(Items()[0]));
                Assert.Contains("Jane Actor", ById(dialog, "btnSelectPoster")!.Properties.HelpText.ValueOrDefault ?? string.Empty); // the name moved from the title to the button's tip

                Items()[1].Patterns.SelectionItem.Pattern.Select();
                int offset = App.LogText().Length;
                ById(dialog, "btnSelectPoster")!.AsButton().Invoke();

                Wait(() => Directory.GetFiles(Folder, "*.jpg", SearchOption.AllDirectories).Any(f => f.Contains(".actors", StringComparison.OrdinalIgnoreCase)),
                    "the chosen photo to be saved in the actors folder");
                Assert.Contains("/a2.jpg", server.Requests);
                Assert.DoesNotContain("[ERR]", App.LogText()[offset..]);
            }
            finally
            {
                CloseIfOpen(dialog);
            }
        });
    }

    [UiFact]
    public void ChangeImage_WhenNoPhotosAreKnown_SaysSo_AndCancelClosesTheDialog()
    {
        ResetLibrary();
        using ImageServer server = new();
        Window dialog = OpenChangeImage(server);
        try
        {
            Wait(() => AllText(dialog).Contains("No Images Found", StringComparison.OrdinalIgnoreCase) || AllText(dialog).Contains("No Posters Found", StringComparison.OrdinalIgnoreCase), "the no-images message");
            Assert.False(ById(dialog, "btnSelectPoster")!.IsEnabled);
            ById(dialog, "btnCancel")!.AsButton().Invoke();
            Wait(() => App.FindWindowByTitle(DialogNames.ChangePersonImageTitle, TimeSpan.FromMilliseconds(300)) is null, "the dialog to close");
        }
        finally
        {
            CloseIfOpen(dialog);
        }
    }
}
