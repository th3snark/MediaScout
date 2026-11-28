using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Tools;
using MediaScout.Helpers;
using MediaScout.TestServices;
using Xunit;

namespace MediaScout.UiTests;

// The "Change Poster / Backdrop / Banner" dialogs, opened by right-clicking the picture in a show's or movie's detail pane. TVDB / TMDB
// offer pictures from the scripted metadata, and the app downloads the chosen one from a small web server the test runs on localhost.
[Trait("Area", "ImageDialogs")]
public class TvImageDialogTests : TvTestBase
{
    public TvImageDialogTests(AppFixture app) : base(app)
    {
    }

    private static string ShowId => "3"; // Slow Horses

    private string ShowDir => ShowFolder(TestLibrary.Plain);

    private void Offer(ImageServer server, params (string Kind, string Name, int Score)[] images) =>
        App.WriteScript(new FakeMetadataScript
        {
            TvImages = new()
            {
                [ShowId] = new() { Series = [.. images.Select(i => new FakeMetadataScript.ImageEntry { Kind = i.Kind, Url = server.Url(i.Name), Score = i.Score })] }
            }
        });

    private Window Open(string imageId, string menuItem, string dialogTitle)
    {
        SelectRow(TestLibrary.Plain);
        AutomationElement image = Retry.WhileNull(() => ById(Main, imageId), TimeSpan.FromSeconds(8), TimeSpan.FromMilliseconds(250)).Result
            ?? throw new InvalidOperationException($"No picture {imageId}. Screenshot: {App.Screenshot("image-missing")}");
        image.RightClick();
        MenuItem(menuItem).Patterns.Invoke.Pattern.Invoke();
        return Dialog(dialogTitle);
    }

    /// <summary>Right-clicks the caption under a picture: the gaps in a tile do not catch the click, so a click there opens the list's own menu.</summary>
    private static void RightClickPicture(AutomationElement tile) => tile.FindFirstDescendant(c => c.ByControlType(ControlType.Text))!.RightClick();

    private static AutomationElement[] Items(Window dialog, string listId) =>
        ById(dialog, listId)!.FindAllDescendants(c => c.ByControlType(ControlType.ListItem));

    [UiFact]
    public void ChangePoster_ListsTheOfferedPostersBestFirst_AndTheChosenOneIsDownloadedAsTheFolderImage()
    {
        ResetLibrary();
        using ImageServer server = new();
        Offer(server, ("Poster", "p1", 3), ("Poster", "p2", 9), ("Backdrop", "b1", 5));
        Window dialog = Open("imgTVPoster", "Change Poster...", DialogNames.ChangePosterTitle);
        try
        {
            Wait(() => Items(dialog, "lstPosters").Length == 2, "the two offered posters to be listed");
            Assert.Contains("p2.jpg", TextOf(Items(dialog, "lstPosters")[0])); // the higher score comes first
            Assert.Contains("p1.jpg", TextOf(Items(dialog, "lstPosters")[1]));
            Assert.DoesNotContain("b1.jpg", AllText(dialog)); // a backdrop is not a poster
            Assert.True(ById(dialog, "btnSelectPoster")!.IsEnabled);

            Items(dialog, "lstPosters")[0].Patterns.SelectionItem.Pattern.Select();
            int offset = App.LogText().Length;
            ById(dialog, "btnSelectPoster")!.AsButton().Invoke();

            string saved = Path.Combine(ShowDir, "folder.jpg");
            Wait(() => File.Exists(saved), "the chosen poster to be saved as folder.jpg");
            Assert.Contains("/p2.jpg", server.Requests);
            Wait(() => App.LogText()[offset..].Contains("Saving Poster as folder.jpg", StringComparison.Ordinal), "the save to be logged");
            Assert.DoesNotContain("[ERR]", App.LogText()[offset..]);
            Wait(() => App.FindWindowByTitle(DialogNames.ChangePosterTitle, TimeSpan.FromMilliseconds(300)) is null, "the dialog to close");
        }
        finally
        {
            CloseIfOpen(dialog);
        }
    }

    [UiFact]
    public void ChangePoster_CancelSavesNothing_AndNoPosterOffered_SaysSo()
    {
        ResetLibrary();
        using ImageServer server = new();
        Offer(server, ("Poster", "p1", 3));
        Window dialog = Open("imgTVPoster", "Change Poster...", DialogNames.ChangePosterTitle);
        try
        {
            Wait(() => Items(dialog, "lstPosters").Length == 1, "the poster to be listed");
            ById(dialog, "btnCancel")!.AsButton().Invoke();
            Wait(() => App.FindWindowByTitle(DialogNames.ChangePosterTitle, TimeSpan.FromMilliseconds(300)) is null, "the dialog to close");
            Assert.False(File.Exists(Path.Combine(ShowDir, "folder.jpg")));
        }
        finally
        {
            CloseIfOpen(dialog);
        }

        Offer(server, ("Backdrop", "b1", 5)); // nothing but a backdrop
        dialog = Open("imgTVPoster", "Change Poster...", DialogNames.ChangePosterTitle);
        try
        {
            Wait(() => AllText(dialog).Contains("No Posters Found", StringComparison.Ordinal), "the no-posters message");
            Assert.Empty(Items(dialog, "lstPosters"));
            Assert.False(ById(dialog, "btnSelectPoster")!.IsEnabled);
            Assert.False(ById(dialog, "btnDownloadAll")!.IsEnabled);
        }
        finally
        {
            CloseIfOpen(dialog);
        }
    }

    [UiFact]
    public void ChangePoster_DownloadAll_SavesEveryOfferedPosterNextToTheFolderImage()
    {
        ResetLibrary();
        using ImageServer server = new();
        Offer(server, ("Poster", "p1", 3), ("Poster", "p2", 9));
        Window dialog = Open("imgTVPoster", "Change Poster...", DialogNames.ChangePosterTitle);
        try
        {
            Wait(() => Items(dialog, "lstPosters").Length == 2, "the posters to be listed");
            ById(dialog, "btnDownloadAll")!.AsButton().Invoke();
            Wait(() => File.Exists(Path.Combine(ShowDir, "folder0.jpg")) && File.Exists(Path.Combine(ShowDir, "folder1.jpg")), "every poster to be saved");
            Assert.Contains("/p1.jpg", server.Requests);
            Assert.Contains("/p2.jpg", server.Requests);
        }
        finally
        {
            CloseIfOpen(dialog);
        }
    }

    [UiFact]
    public void ChangePoster_ListsTheShowsLocalPosters_DeleteAsksFirst_AndALocalOneCanBeChosen()
    {
        ResetLibrary();
        using ImageServer server = new();
        Offer(server, ("Poster", "p1", 3));
        File.WriteAllBytes(Path.Combine(ShowDir, "folder1.jpg"), ImageServer.Picture("local one"));
        File.WriteAllBytes(Path.Combine(ShowDir, "folder2.jpg"), ImageServer.Picture("local two"));
        Window dialog = Open("imgTVPoster", "Change Poster...", DialogNames.ChangePosterTitle);
        try
        {
            Wait(() => Items(dialog, "lstLocalPosters").Length == 2, "the two local posters to be listed");

            // Delete asks first; No keeps the file, Yes removes it.
            Items(dialog, "lstLocalPosters")[0].Patterns.SelectionItem.Pattern.Select();
            RightClickPicture(Items(dialog, "lstLocalPosters")[0]);
            MenuItem("Delete").Patterns.Invoke.Pattern.Invoke();
            Press(Dialog(MessageCaptions.DeleteImage), "No");
            Wait(() => App.FindWindowByTitle(MessageCaptions.DeleteImage, TimeSpan.FromMilliseconds(300)) is null, "the question to close");
            Assert.Equal(2, Directory.GetFiles(ShowDir, "folder?.jpg").Length);

            RightClickPicture(Items(dialog, "lstLocalPosters")[0]);
            MenuItem("Delete").Patterns.Invoke.Pattern.Invoke();
            Press(Dialog(MessageCaptions.DeleteImage), "Yes");
            Wait(() => Items(dialog, "lstLocalPosters").Length == 1, "the deleted poster to leave the list");
            Assert.Single(Directory.GetFiles(ShowDir, "folder?.jpg"));

            // Choosing the remaining local poster copies it over folder.jpg without downloading anything.
            string remaining = Directory.GetFiles(ShowDir, "folder?.jpg")[0];
            byte[] bytes = File.ReadAllBytes(remaining);
            Items(dialog, "lstLocalPosters")[0].Patterns.SelectionItem.Pattern.Select();
            int downloads = server.Requests.Count(r => r != "/p1.jpg");
            ById(dialog, "btnSelectPoster")!.AsButton().Invoke();
            Wait(() => File.Exists(Path.Combine(ShowDir, "folder.jpg")), "the local poster to become folder.jpg");
            Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(ShowDir, "folder.jpg")));
            Assert.Equal(downloads, server.Requests.Count(r => r != "/p1.jpg"));
        }
        finally
        {
            CloseIfOpen(dialog);
        }
    }

    [UiFact]
    public void ChangeBackdrop_HasItsOwnName_ListsOnlyBackdrops_AndTheChosenOneIsSaved()
    {
        ResetLibrary();
        using ImageServer server = new();
        Offer(server, ("Poster", "p1", 3), ("Backdrop", "b1", 5), ("Backdrop", "b2", 8));
        WithKodiMetadata(() =>
        {
            Window dialog = Open("imgTVBackdrop", "Change Backdrop...", DialogNames.ChangeBackdropTitle);
            try
            {
                Wait(() => Items(dialog, "lstPosters").Length == 2, "the two backdrops to be listed");
                Assert.Contains("b2.jpg", TextOf(Items(dialog, "lstPosters")[0]));
                Assert.DoesNotContain("p1.jpg", AllText(dialog));

                Items(dialog, "lstPosters")[0].Patterns.SelectionItem.Pattern.Select();
                ById(dialog, "btnSelectPoster")!.AsButton().Invoke();
                Wait(() => File.Exists(Path.Combine(ShowDir, "fanart.jpg")), "the backdrop to be saved as fanart.jpg (Kodi metadata is on)");
                Assert.Contains("/b2.jpg", server.Requests);
            }
            finally
            {
                CloseIfOpen(dialog);
            }
        });
    }

    [UiFact]
    public void ChangeBanner_ListsOnlyBanners_AndTheChosenOneIsSaved()
    {
        ResetLibrary();
        using ImageServer server = new();
        Offer(server, ("Poster", "p1", 3), ("Banner", "n1", 5), ("Banner", "n2", 8));
        Window dialog = Open("imgTVBanner", "Change Banner...", DialogNames.ChangeTVBannerTitle);
        try
        {
            Wait(() => Items(dialog, "lstPosters").Length == 2, "the two banners to be listed");
            Assert.DoesNotContain("p1.jpg", AllText(dialog));

            Items(dialog, "lstPosters")[0].Patterns.SelectionItem.Pattern.Select();
            ById(dialog, "btnSelectBanner")!.AsButton().Invoke();
            Wait(() => Directory.GetFiles(ShowDir, "*.jpg").Any(f => Path.GetFileName(f).Contains("banner", StringComparison.OrdinalIgnoreCase)),
                $"the banner to be saved ({string.Join(", ", Directory.GetFiles(ShowDir).Select(Path.GetFileName))})");
            Assert.Contains("/n2.jpg", server.Requests);
        }
        finally
        {
            CloseIfOpen(dialog);
        }
    }
}
