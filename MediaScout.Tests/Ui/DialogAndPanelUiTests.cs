using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Controls;
using MediaScout.Enums;
using MediaScout.GUITypes;
using MediaScout.Helpers;
using MediaScout.MetadataService.TMDB.v3;
using MediaScout.MetadataService.TVDB.v4;
using MediaScout.Models.XML;
using MediaScout.Models;
using MediaScout.Panels;
using MediaScout.SettingsPanels;
using MediaScout.Services;
using MediaScout.ViewModels;
using MediaScout.ViewModels.Settings;
using MediaScout.Tests.Support;
using Xunit;

namespace MediaScout.Tests;

/// <summary>Stands in for <c>MainWindow</c>: the panels bind to these two properties through an ancestor-window lookup.</summary>
internal sealed class PanelHostWindow : Window
{
    public static readonly DependencyProperty AppFontSizeProperty =
        DependencyProperty.Register(nameof(AppFontSize), typeof(double), typeof(PanelHostWindow), new PropertyMetadata(14.0));

    public static readonly DependencyProperty GalleryViewModeProperty =
        DependencyProperty.Register(nameof(GalleryViewMode), typeof(GalleryViewMode), typeof(PanelHostWindow), new PropertyMetadata(GalleryViewMode.LargeIcons));

    public double AppFontSize
    {
        get => (double)GetValue(AppFontSizeProperty);
        set => SetValue(AppFontSizeProperty, value);
    }

    public GalleryViewMode GalleryViewMode
    {
        get => (GalleryViewMode)GetValue(GalleryViewModeProperty);
        set => SetValue(GalleryViewModeProperty, value);
    }
}

/// <summary>
/// Opens each dialog, panel and control and fails on any XAML binding error. Left out on purpose: SettingsDialog (needs the real
/// MainWindow and syncs the live settings backup when it closes) and UpdateDialog (its constructor needs a Velopack locator,
/// which only exists in an installed copy).
/// </summary>
public class DialogAndPanelUiTests
{
    private static readonly string[] Dialogs =
    [
        nameof(AboutDialog),
        nameof(CreditsDialog),
        nameof(SavePresetAsDialog),
        nameof(OpenPresetDialog),
        nameof(PromptForSearchTermDialog),
        nameof(SelectResultDialog),
        nameof(SubtitleSelectionDialog),
        nameof(TitleSelectionDialog),
        nameof(TitleOverridesDialog) + "TV",
        nameof(TitleOverridesDialog) + "Movie",
        nameof(FoldersDialog) + "Movies",
        nameof(FoldersDialog) + "TV",
        nameof(MetadataServicesDialog),
        nameof(SubtitleManagementDialog),
    ];

    // Their Loaded handlers call the metadata services and would fail on the fake's empty results, so these are only
    // built (which parses the XAML and resolves its static resources), not shown.
    private static readonly string[] BuiltOnlyDialogs =
    [
        nameof(ChangeImageDialog),
        nameof(ChangePersonImageDialog),
        nameof(ChangeTVBannerDialog),
        nameof(ProcessAllMoviesDialog),
    ];

    private static readonly string[] Controls =
    [
        nameof(GalleryViewModeSwitcher),
        nameof(ImageUserControl),
        nameof(RevealableSecretUserControl),
    ];

    private static readonly string[] Panels =
    [
        nameof(MediaListPanel),
        nameof(MovieDetailPanel),
        nameof(MovieFilePanel),
        nameof(MovieListPanel),
        nameof(TVShowDetailPanel),
        nameof(TVShowEpisodesPanel),
        nameof(TVShowListPanel),
        nameof(TVShowSeasonsPanel),
        nameof(TranscriptPanel),
    ];

    // One test, not a theory, and the ONLY [WpfFact] in the assembly: the Application, its unfrozen theme brushes and
    // (for the real MainWindow) AvalonDock's use of Application.Current.Dispatcher all belong to the one thread that
    // created the Application, and every [WpfFact] gets its own thread - so a second UI test would find the Application
    // on a dead thread. Add new UI checks as helpers called from here. Failures are collected so all are reported.
    [WpfFact]
    public async Task EveryDialogAndPanel_Opens_WithoutBindingErrors()
    {
        using WindowHost host = new();
        List<string> failures = [];

        foreach (string name in Dialogs)
        {
            await Check(host, failures, name, () => CreateDialog(name), checkTextBoxAlignment: true, detectClipping: true);
        }

        foreach (string name in Panels)
        {
            await Check(host, failures, name, () => new PanelHostWindow { Content = CreatePanel(name), Width = 800, Height = 600 });
        }

        foreach (string name in BuiltOnlyDialogs)
        {
            try
            {
                CreateBuiltOnlyDialog(name).Close();
            }
            catch (Exception ex)
            {
                failures.Add($"{name}: {ex.GetType().Name}: {ex.Message}");
            }
        }

        // Process All Movies is only built above because its Loaded handler searches; with no movies to look up it finishes at
        // once, so rows added by hand can be shown to check the grid's column widths and footer.
        await Check(host, failures, "ProcessAllMoviesDialog_Rows", CreateProcessAllMoviesWithRows, detectClipping: true);
        await Check(host, failures, "SubtitleSelectionDialog_Rows", CreateSubtitleSelectionWithRows, detectClipping: true);

        // A popup is not part of a window render, so show the dropdown item's template on its own, with a real poster file.
        await Check(host, failures, "ProcessAllMoviesDialog_ResultItem", CreateResultItemWindow);

        foreach (string name in Controls)
        {
            await Check(host, failures, name, () => new PanelHostWindow { Content = CreateControl(name), Width = 800, Height = 600 });
        }

        await Guard(failures, nameof(SeasonsPanel_ShowsSeasonTitleAndOverview_WithoutBindingErrors), () => SeasonsPanel_ShowsSeasonTitleAndOverview_WithoutBindingErrors(host));
        await Guard(failures, nameof(OverrideBadge_FollowsOverrideStatus_WithoutBindingErrors), () => OverrideBadge_FollowsOverrideStatus_WithoutBindingErrors(host));
        await CheckClearOverridesMenuItem(host, failures);
        await CheckSearchTextBox(host, failures);
        await CheckTileScale(failures);
        await Guard(failures, nameof(CheckSessionBadgeStrip), () => CheckSessionBadgeStrip(failures));
        await CheckTitleOverridesDialogStates(host, failures);
        await CheckSettingsPanelExamples(host, failures);
        await CheckSettingsPanelsFitTheDialog(host, failures);
        await CheckSettingsDialogTabsRender(host, failures);
        await CheckAboutDialogGrowsWithItsText(failures);
        await CheckAboutDialogCentersOnItsOwner(failures);
        await CheckDisabledButtonsStayDark(failures);
        await CheckFirstRunWizardPages(host, failures);
        await CheckMetadataServicesDialogShowsBothCards(failures);
        await CheckMainWindowOverridesUi(host, failures);
        await Guard(failures, nameof(CheckAppMessageBox), () => CheckAppMessageBox(host, failures));

        // Finalizers of the closed windows (PasswordBox, bitmaps) otherwise run later, during other tests, and intermittently
        // crashed the test host about one run in four.
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    // A titled season shows "Season N: Title" plus its overview; an untitled one shows its folder name exactly as before and
    // collapses the overview row. Title comes from season.nfo, or failing that the show's tvshow.nfo <namedseason> (Kodi).
    private static async Task SeasonsPanel_ShowsSeasonTitleAndOverview_WithoutBindingErrors(WindowHost host)
    {
        string root = Path.Combine(Path.GetTempPath(), "MediaScoutSeasonPanel_" + Guid.NewGuid().ToString("N"));
        string showFolder = Path.Combine(root, "Slow Horses");
        foreach (string season in new[] { "Season 01", "Season 02", "Season 03" })
        {
            Directory.CreateDirectory(Path.Combine(showFolder, season));
        }

        File.WriteAllText(
            Path.Combine(showFolder, "Season 01", "season.nfo"),
            "<?xml version=\"1.0\"?><season><title>Slow Horses</title><plot>Jackson Lamb leads a team of exiled spies.</plot><seasonnumber>1</seasonnumber></season>");

        try
        {
            GUITypes.TVShow show = new(showFolder, "Slow Horses", false);
            Models.NFO.TVShowNFO nfo = new();
            nfo.NamedSeasons.Add(new Models.NFO.NamedSeasonNFO { Number = 2, Name = "Spook Street" });
            show.TVShowNFO = nfo;

            TVShowSeasonsPanel panel = new() { DataContext = show };
            PanelHostWindow window = new() { Content = panel, Width = 800, Height = 700 };
            int errorsBefore = host.BindingErrors.Count;
            window.Show();
            await WindowHost.Settle(window);

            System.ComponentModel.ICollectionView view = System.Windows.Data.CollectionViewSource.GetDefaultView(show.SeasonCollection);

            string[] Texts() => [.. WindowHost.Descendants<TextBlock>(panel).Where(t => t.Visibility == Visibility.Visible).Select(t => t.Text)];

            view.MoveCurrentToPosition(0);
            await WindowHost.Settle(window);
            Assert.Contains("Season 1: Slow Horses", Texts());
            Assert.Contains("Jackson Lamb leads a team of exiled spies.", Texts());

            view.MoveCurrentToPosition(1);
            await WindowHost.Settle(window);
            Assert.Contains("Season 2: Spook Street", Texts());

            view.MoveCurrentToPosition(2);
            await WindowHost.Settle(window);
            Assert.Contains("Season 03", Texts());
            Assert.DoesNotContain(Texts(), t => t.Contains("Jackson Lamb"));

            string[] errors = [.. host.BindingErrors.Skip(errorsBefore).Where(e => e.Length > 0).Select(e => e.Trim())];
            window.Close();
            Assert.True(errors.Length == 0, string.Join(Environment.NewLine, errors));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // The list badge: hidden with no overrides, accent glyph when active, warning glyph when ignored after a re-match.
    private static async Task OverrideBadge_FollowsOverrideStatus_WithoutBindingErrors(WindowHost host)
    {
        string root = Path.Combine(Path.GetTempPath(), "MediaScoutBadge_" + Guid.NewGuid().ToString("N"));
        string showFolder = Path.Combine(root, "The Bridge");
        Directory.CreateDirectory(showFolder);

        try
        {
            GUITypes.TVShow show = new(showFolder, "The Bridge", false) { ID = "A" };
            TextBlock badge = new() { DataContext = show };
            badge.SetResourceReference(FrameworkElement.StyleProperty, "AppOverrideBadgeStyle");
            PanelHostWindow window = new() { Content = badge, Width = 300, Height = 100 };
            int errorsBefore = host.BindingErrors.Count;
            window.Show();
            await WindowHost.Settle(window);
            Assert.Equal(Visibility.Collapsed, badge.Visibility);

            TitleOverridesStore.Save(showFolder, new TitleOverrides { MatchedId = "A", SeasonNameFormat = "{1}" });
            show.RefreshOverrideStatus();
            await WindowHost.Settle(window);
            Assert.Equal(Visibility.Visible, badge.Visibility);
            string active = badge.Text;

            show.ID = "B";
            await WindowHost.Settle(window);
            Assert.Equal(Visibility.Visible, badge.Visibility);
            Assert.NotEqual(active, badge.Text);

            string[] errors = [.. host.BindingErrors.Skip(errorsBefore).Where(e => e.Length > 0).Select(e => e.Trim())];
            window.Close();
            Assert.True(errors.Length == 0, string.Join(Environment.NewLine, errors));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // The single-title "Clear Naming Overrides" menu item is only shown while the title has a sidecar. Run from inside
    // EveryDialogAndPanel_Opens_WithoutBindingErrors rather than as its own test: instantiating a WPF-UI MenuItem on a
    // separate test's UI thread left unfrozen theme resources behind that broke the dialogs checked afterwards (same
    // single-thread reason noted on that test). The item gets the title as its DataContext directly - a context menu
    // inherits it from its placement target, which was confirmed with an opened menu.
    private static async Task CheckClearOverridesMenuItem(WindowHost host, List<string> failures)
    {
        string root = Path.Combine(Path.GetTempPath(), "MediaScoutClearMenu_" + Guid.NewGuid().ToString("N"));
        string showFolder = Path.Combine(root, "The Bridge");
        Directory.CreateDirectory(showFolder);

        try
        {
            GUITypes.TVShow show = new(showFolder, "The Bridge", false) { ID = "A" };
            MenuItem item = new() { Header = "Clear Naming Overrides", DataContext = show };
            item.SetResourceReference(FrameworkElement.StyleProperty, "AppClearOverridesMenuItemStyle");
            PanelHostWindow window = new() { Content = new Menu { Items = { item } }, Width = 300, Height = 100 };
            int errorsBefore = host.BindingErrors.Count;
            window.Show();
            await WindowHost.Settle(window);

            void Expect(Visibility expected, string when)
            {
                if (item.Visibility != expected)
                {
                    failures.Add($"ClearOverridesMenuItem: expected {expected} {when} but was {item.Visibility}");
                }
            }

            Expect(Visibility.Collapsed, "with no overrides");

            TitleOverridesStore.Save(showFolder, new TitleOverrides { MatchedId = "A", SeasonNameFormat = "{1}" });
            show.RefreshOverrideStatus();
            await WindowHost.Settle(window);
            Expect(Visibility.Visible, "with active overrides");

            show.ID = "B";
            await WindowHost.Settle(window);
            Expect(Visibility.Visible, "with ignored overrides");

            TitleOverridesStore.Clear(showFolder, recycle: false);
            show.RefreshOverrideStatus();
            await WindowHost.Settle(window);
            Expect(Visibility.Collapsed, "after clearing");

            failures.AddRange(host.BindingErrors.Skip(errorsBefore).Where(e => e.Length > 0).Select(e => $"ClearOverridesMenuItem: {e.Trim()}"));
            window.Close();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // Gallery tiles follow the application font size: a tile marked to follow it is scaled by the window's AppFontSize against the
    // 14 point baseline, and keeps up when the setting changes.
    private sealed class ScaleHostWindow : Window
    {
        public static readonly DependencyProperty AppFontSizeProperty = DependencyProperty.Register(nameof(AppFontSize), typeof(double), typeof(ScaleHostWindow), new PropertyMetadata(14.0));

        public double AppFontSize
        {
            get => (double)GetValue(AppFontSizeProperty);
            set => SetValue(AppFontSizeProperty, value);
        }
    }

    private static async Task CheckTileScale(List<string> failures)
    {
        ScaleHostWindow window = new() { Width = 200, Height = 100 };
        Grid tile = new();
        TileScale.SetFollowsAppFontSize(tile, true);
        window.Content = tile;
        window.Show();
        await WindowHost.Settle(window);

        void Expect(bool condition, string what)
        {
            if (!condition)
            {
                failures.Add($"TileScale: {what}");
            }
        }

        System.Windows.Media.ScaleTransform? scale = tile.LayoutTransform as System.Windows.Media.ScaleTransform;
        Expect(scale != null && scale.ScaleX == 1 && scale.ScaleY == 1, "a tile at the 14 point baseline should not be scaled");

        window.AppFontSize = 28;
        await WindowHost.Settle(window);
        Expect(scale != null && scale.ScaleX == 2 && scale.ScaleY == 2, "a tile should double when the font size doubles");

        TileScale.SetFollowsAppFontSize(tile, false);
        Expect(tile.LayoutTransform == System.Windows.Media.Transform.Identity, "a tile that stops following should go back to its normal size");
        window.Close();
    }

    // The session badge strip after a movie / show: hidden until the feature is on and something was done, one glyph per kind in
    // a fixed order, redrawn when the store changes, and following the item when its folder path changes.
    private static async Task CheckSessionBadgeStrip(List<string> failures)
    {
        MediaScout.Services.SessionActivityStore store = MediaScout.Services.SessionActivityStore.Current;
        string folder = Path.Combine(Path.GetTempPath(), "MediaScoutBadgeStrip-" + Guid.NewGuid().ToString("N"));
        string other = folder + "-moved";
        MediaScout.Controls.SessionBadgeStrip strip = new() { FolderPath = folder };
        PanelHostWindow window = new() { Content = strip, Width = 300, Height = 100 };

        void Expect(bool condition, string what)
        {
            if (!condition)
            {
                failures.Add($"SessionBadgeStrip: {what}");
            }
        }

        try
        {
            store.Enabled = false;
            store.Clear();
            window.Show();
            await WindowHost.Settle(window);
            Expect(strip.Visibility == Visibility.Collapsed, "should be hidden while the feature is off");

            store.Enabled = true;
            store.Record(folder, MediaScout.Services.SessionActivity.Processed);
            store.Record(folder, MediaScout.Services.SessionActivity.Subtitles);
            await WindowHost.Settle(window);
            Expect(strip.Visibility == Visibility.Visible && strip.Children.Count == 2, "should show one glyph per thing done");
            Expect(strip.ToolTip is string tip && tip.Contains("Processed") && tip.Contains("Subtitles"), "its tooltip should list what was done");

            strip.FolderPath = other;
            Expect(strip.Visibility == Visibility.Collapsed, "should hide for a folder nothing was done to");
            store.Move(folder, other);
            await WindowHost.Settle(window);
            Expect(strip.Children.Count == 2, "should follow a folder that was renamed");

            store.Record(other, MediaScout.Services.SessionActivity.Fetched);
            store.Record(other, MediaScout.Services.SessionActivity.Stripped);
            store.Record(other, MediaScout.Services.SessionActivity.Artwork);
            await WindowHost.Settle(window);
            Expect(strip.Children.Count == 5, "should show all five kinds");
            Expect(strip.Children.OfType<Border>().Count() == 5
                   && strip.Children.OfType<Border>().All(b => b.Background is SolidColorBrush { Color.A: 255 } && b.Child is TextBlock { Foreground: SolidColorBrush { Color: var c } } && c == Colors.White),
                   "each badge should be a white glyph on a solid disc, so it stands out on a white list");
            WindowHost.CaptureIfRequested(window, "SessionBadgeStrip_AllKinds");

            store.Enabled = false;
            await WindowHost.Settle(window);
            Expect(strip.Visibility == Visibility.Collapsed, "should hide again when the feature is switched off");
        }
        finally
        {
            store.Enabled = false;
            store.Clear();
            window.Close();
        }
    }

    // The search box in its two modes. Delayed (the Process All Movies grid): hint while empty, Enter and the button raise
    // Search. Instant (the lists): typing raises Search once it pauses, the button and Escape clear the text.
    private static async Task CheckSearchTextBox(WindowHost host, List<string> failures)
    {
        SearchTextBox box = new() { Width = 220, SearchMode = SearchMode.Delayed };
        int searches = 0;
        box.Search += (_, _) => searches++;
        PanelHostWindow window = new() { Content = box, Width = 300, Height = 100 };
        int errorsBefore = host.BindingErrors.Count;
        window.Show();
        await WindowHost.Settle(window);

        void Expect(bool condition, string what)
        {
            if (!condition)
            {
                failures.Add($"SearchTextBox: {what}");
            }
        }

        Label hint = (Label)box.Template.FindName("LabelText", box);
        Button button = (Button)box.Template.FindName("PART_SearchButton", box);
        Expect(!box.HasText && hint.Visibility == Visibility.Visible, "an empty box should show its hint");

        box.Text = "Alien";
        await WindowHost.Settle(window);
        Expect(box.HasText && hint.Visibility != Visibility.Visible, "typing should hide the hint");

        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Expect(searches == 1, "the button should raise Search when there is text");

        PresentationSource source = PresentationSource.FromVisual(box)!;
        box.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, source, 0, System.Windows.Input.Key.Enter)
        { RoutedEvent = System.Windows.UIElement.KeyDownEvent });
        Expect(searches == 2, "Enter should raise Search");

        box.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, source, 0, System.Windows.Input.Key.Escape)
        { RoutedEvent = System.Windows.UIElement.KeyDownEvent });
        Expect(box.Text.Length == 5, "Escape should leave the text alone in Delayed mode");

        box.Text = string.Empty;
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Expect(searches == 2, "the button should do nothing while the box is empty");
        window.Close();

        // Instant mode (the default).
        SearchTextBox instant = new() { Width = 220 };
        int instantSearches = 0;
        instant.Search += (_, _) => instantSearches++;
        PanelHostWindow instantWindow = new() { Content = instant, Width = 300, Height = 100 };
        instantWindow.Show();
        await WindowHost.Settle(instantWindow);

        System.Windows.Shapes.Path icon = (System.Windows.Shapes.Path)instant.Template.FindName("SearchIcon", instant);
        string magnifier = icon.Data.ToString();

        instant.Text = "Alien";
        Expect(instantSearches == 0, "an Instant search should wait for typing to pause, not run on the first key");
        await Task.Delay(900);
        await WindowHost.Settle(instantWindow);
        Expect(instantSearches == 1, $"an Instant search should run once typing pauses (ran {instantSearches} times)");

        Expect(icon.Data.ToString() != magnifier, "an Instant box with text should show the clear cross instead of the magnifier");

        ((Button)instant.Template.FindName("PART_SearchButton", instant)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Expect(instant.Text.Length == 0, "the button should clear the text in Instant mode");

        instant.Text = "Heat";
        instant.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, PresentationSource.FromVisual(instant)!, 0, System.Windows.Input.Key.Escape)
        { RoutedEvent = System.Windows.UIElement.KeyDownEvent });
        Expect(instant.Text.Length == 0, "Escape should clear the text in Instant mode");

        failures.AddRange(host.BindingErrors.Skip(errorsBefore).Where(e => e.Length > 0).Select(e => $"SearchTextBox: {e.Trim()}"));
        instantWindow.Close();
    }

    // The overrides dialog's live preview and detection warnings, driven by typing into the real boxes. Also captured to
    // PNG when MEDIASCOUT_UI_SHOTS is set, so the layout can be looked at (a long preview line once ran off the edge).
    private static async Task CheckTitleOverridesDialogStates(WindowHost host, List<string> failures)
    {
        int errorsBefore = host.BindingErrors.Count;
        NamingPreviewSample sample = new()
        {
            Title = "Storyville",
            Year = "2003",
            SeasonNumber = 2023,
            SeasonStartYear = "2023",
            SeasonEndYear = "2023",
            SpecialsStartYear = "2003",
            SpecialsEndYear = "2023",
            EpisodeName = "A Long Episode Name For The Preview Line",
            CurrentFolderName = "Storyville"
        };
        TitleOverridesDialog dialog = new("Storyville", Path.Combine(Path.GetTempPath(), "MediaScoutUiTests"), "88", isTv: true, sample);
        dialog.Show();
        await WindowHost.Settle(dialog);

        TextBox Box(string name) => (TextBox)dialog.FindName(name);
        TextBlock Block(string name) => (TextBlock)dialog.FindName(name);
        Label PreviewLabel(string name) => (Label)dialog.FindName(name);
        string PreviewText(string name) => ((TextBlock)PreviewLabel(name).Content).Text;

        void Expect(bool condition, string what)
        {
            if (!condition)
            {
                failures.Add($"TitleOverridesDialog: {what}");
            }
        }

        Expect(Block("txtSeasonWarning").Visibility == Visibility.Collapsed, "no season warning with a blank override");
        Expect(Block("txtSpecialWarning").Visibility == Visibility.Collapsed, "no Specials warning with a blank override");
        Expect(PreviewText("lblSeasonPreview").Contains("(global)", StringComparison.Ordinal), "a blank override previews the global format");

        Box("txtSeasonFormat").Text = "{1}";
        Box("txtSpecialFormat").Text = "Extras";
        Box("txtFolderFormat").Text = "{0} ({1})";
        Box("txtFileFormat").Text = "{0} - {1}x{3} - {2} - {9}";
        await WindowHost.Settle(dialog);
        Expect(Block("txtSeasonWarning").Visibility == Visibility.Collapsed, "a bare {1} Season Format is recognised by its shape, so no warning");
        Expect(Block("txtSpecialWarning").Visibility == Visibility.Visible, "a Specials Format the list cannot recognise shows the warning");
        Expect(PreviewText("lblSeasonPreview").StartsWith("Ex: 2023", StringComparison.Ordinal), "the Season preview shows the override result");

        Box("txtSeasonFormat").Text = "{0} ({2})";
        await WindowHost.Settle(dialog);
        Expect(Block("txtSeasonWarning").Visibility == Visibility.Visible, "a Season Format without the season number shows the warning");
        WindowHost.CaptureIfRequested(dialog, "TitleOverridesDialog_Warnings");

        Box("txtSeasonFormat").Text = "Season {1}";
        Box("txtSpecialFormat").Text = "Specials";
        await WindowHost.Settle(dialog);
        Expect(Block("txtSeasonWarning").Visibility == Visibility.Collapsed, "the warning clears once the season number is back");
        Expect(Block("txtSpecialWarning").Visibility == Visibility.Collapsed, "the warning clears for a recognised Specials format");

        Box("txtSeasonFormat").Text = "Season {1";
        await WindowHost.Settle(dialog);
        Expect(PreviewText("lblSeasonPreview").Contains("invalid", StringComparison.Ordinal), "a broken format previews as invalid");
        Expect(Block("txtSeasonWarning").Visibility == Visibility.Collapsed, "a broken format does not also warn");
        WindowHost.CaptureIfRequested(dialog, "TitleOverridesDialog_InvalidFormat");

        failures.AddRange(host.BindingErrors.Skip(errorsBefore).Where(e => e.Length > 0).Select(e => $"TitleOverridesDialog states: {e.Trim()}"));
        dialog.Close();
    }

    // The real MainWindow with fake services: the list-row badge, the new menu entries and their busy gating.
    private static async Task CheckMainWindowOverridesUi(WindowHost host, List<string> failures)
    {
        string root = Path.Combine(Path.GetTempPath(), "MediaScoutMainWindow_" + Guid.NewGuid().ToString("N"));
        string withOverrides = Path.Combine(root, "The Bridge");
        string ignored = Path.Combine(root, "Storyville");
        string plain = Path.Combine(root, "Slow Horses");
        foreach (string folder in new[] { withOverrides, ignored, plain })
        {
            Directory.CreateDirectory(folder);
        }

        try
        {
            TitleOverridesStore.Save(withOverrides, new TitleOverrides { MatchedId = "1", SeasonNameFormat = "Season {1}" });
            TitleOverridesStore.Save(ignored, new TitleOverrides { MatchedId = "OLD", SeasonNameFormat = "Season {1}" });

            int errorsBefore = host.BindingErrors.Count;
            List<string> strippingAsked = [];
            IDialogService declineStrip = FakeService.Create<IDialogService>(("ConfirmStrip", (Func<object?[], object?>)(a => { strippingAsked.Add((string)a[0]!); return false; })));
            MainWindow window = MainWindowHost.Create(out MovieListViewModel movies, out TVShowListViewModel tvShows, declineStrip);
            window.Width = 1000;
            window.Height = 600;
            window.Show();
            await WindowHost.Settle(window);
            await WindowHost.Settle(window);

            void Expect(bool condition, string what)
            {
                if (!condition)
                {
                    failures.Add($"MainWindow: {what}");
                }
            }

            window.ActivateTab(2); // the TV Shows tab; the window opens on Movies
            for (int i = 0; i < 5; i++)
            {
                await WindowHost.Settle(window); // let the tab's own (empty) reload finish before adding items
            }

            // The app binds the list only once a TV folder is configured; bind it the way the app does (no folder is set here).
            ((FrameworkElement)window.FindName("tvShowListPanel")).DataContext = tvShows.TVShowsView;
            tvShows.TVShows.Add(new GUITypes.TVShow(withOverrides, "The Bridge", false) { ID = "1" });
            tvShows.TVShows.Add(new GUITypes.TVShow(ignored, "Storyville", false) { ID = "2" });
            tvShows.TVShows.Add(new GUITypes.TVShow(plain, "Slow Horses", false) { ID = "3" });
            // The list fills through a dispatching collection, so give it a few turns of the dispatcher.
            ListView? list = null;
            for (int attempt = 0; attempt < 10 && list == null; attempt++)
            {
                await WindowHost.Settle(window);
                list = WindowHost.Descendants<ListView>(window).FirstOrDefault(l => l.Items.Count == 3);
            }

            if (list == null)
            {
                failures.Add("MainWindow: no list with the 3 added shows; lists found: " + string.Join(", ", WindowHost.Descendants<ListView>(window).Select(l => $"{l.Name}:{l.Items.Count}:{l.ActualWidth}")) + $"; VM TVShows={tvShows.TVShows.Count} view={tvShows.TVShowsView.Count}");
                window.Hide(); // not Close(): MainWindow.Window_Closed shuts the Application down
                return;
            }
            TextBlock? BadgeFor(string folderName)
            {
                ListViewItem? row = list.ItemContainerGenerator.Items.Cast<GUITypes.TVShow>().Select((s, i) => (s, i)).Where(t => t.s.FolderName == folderName)
                    .Select(t => (ListViewItem?)list.ItemContainerGenerator.ContainerFromIndex(t.i)).FirstOrDefault();
                return row == null ? null : WindowHost.Descendants<TextBlock>(row).FirstOrDefault(t => t.Style == window.FindResource("AppOverrideBadgeStyle"));
            }

            TextBlock? activeBadge = BadgeFor("The Bridge");
            TextBlock? ignoredBadge = BadgeFor("Storyville");
            TextBlock? plainBadge = BadgeFor("Slow Horses");
            Expect(activeBadge != null && activeBadge.Visibility == Visibility.Visible, "a show with overrides shows the badge");
            Expect(ignoredBadge != null && ignoredBadge.Visibility == Visibility.Visible && ignoredBadge.Text != activeBadge?.Text, "a show whose overrides are ignored shows the warning badge");
            Expect(plainBadge != null && plainBadge.Visibility == Visibility.Collapsed, "a show without overrides shows no badge");
            WindowHost.CaptureIfRequested(window, "MainWindow_TVShowList");

            // A row is as wide as the list, never wider: a long name ends in an ellipsis and the session badges stay in view.
            // The list used to scroll sideways, so the longest name widened every row and pushed the badges off the right edge.
            string longFolder = Path.Combine(root, "A Show Whose Folder Name Is Far Too Long To Fit In The List Without Being Cut Short (2011)");
            Directory.CreateDirectory(longFolder);
            MediaScout.Services.SessionActivityStore badges = MediaScout.Services.SessionActivityStore.Current;
            bool badgesWereOn = badges.Enabled;
            try
            {
                badges.Enabled = true;
                badges.Record(longFolder, MediaScout.Services.SessionActivity.Processed);
                tvShows.TVShows.Add(new GUITypes.TVShow(longFolder, Path.GetFileName(longFolder), false) { ID = "4" });
                MediaScout.Controls.SessionBadgeStrip? strip = null;
                for (int attempt = 0; attempt < 10 && strip == null; attempt++)
                {
                    await WindowHost.Settle(window);
                    strip = WindowHost.Descendants<MediaScout.Controls.SessionBadgeStrip>(list).FirstOrDefault(b => b.FolderPath == longFolder && b.Visibility == Visibility.Visible);
                }

                if (strip == null)
                {
                    Expect(false, "the long-named show shows its session badge");
                }
                else
                {
                    double right = strip.TransformToAncestor(list).Transform(new Point(strip.ActualWidth, 0)).X;
                    Expect(right <= list.ActualWidth, $"the session badge of a long-named show stays inside the list (right edge {right:0} of {list.ActualWidth:0})");
                    TextBlock? name = WindowHost.Descendants<TextBlock>(VisualTreeHelper.GetParent(strip)).FirstOrDefault(t => t.Text == Path.GetFileName(longFolder));
                    Expect(name != null && name.TextTrimming == TextTrimming.CharacterEllipsis, "a long show name ends in an ellipsis");
                }

                WindowHost.CaptureIfRequested(window, "MainWindow_TVShowList_LongName");
            }
            finally
            {
                badges.Clear();
                badges.Enabled = badgesWereOn;
            }

            ContextMenu series = (ContextMenu)window.FindResource("SeriesMenu");
            Expect(series.Items.OfType<MenuItem>().Any(m => (string)m.Header == "Naming Overrides..."), "the show menu has Naming Overrides...");
            Expect(series.Items.OfType<MenuItem>().Any(m => (string)m.Header == "Clear Naming Overrides"), "the show menu has Clear Naming Overrides");
            Expect(((ContextMenu)window.FindResource("MultipleSeriesMenu")).Items.OfType<MenuItem>().Any(m => (string)m.Header == "Clear Naming Overrides"), "the multi-select show menu has Clear Naming Overrides");
            Expect(((ContextMenu)window.FindResource("MoviesMenu")).Items.OfType<MenuItem>().Any(m => (string)m.Header == "Clear Naming Overrides"), "the movie menu has Clear Naming Overrides");
            Expect(((ContextMenu)window.FindResource("MultipleMoviesMenu")).Items.OfType<MenuItem>().Any(m => (string)m.Header == "Clear Naming Overrides"), "the multi-select movie menu has Clear Naming Overrides");

            MenuItem tools = WindowHost.Descendants<MenuItem>(window).First(m => ((m.Header as string) ?? string.Empty).Contains("Tools", StringComparison.Ordinal));
            string[] toolHeaders = [.. tools.Items.OfType<MenuItem>().Select(m => (string)m.Header)];
            Expect(toolHeaders.Any(h => h.Contains("Clear All TV Show Naming", StringComparison.Ordinal)), "Tools has Clear All TV Show Naming Overrides");
            Expect(toolHeaders.Any(h => h.Contains("Clear All Movie Naming", StringComparison.Ordinal)), "Tools has Clear All Movie Naming Overrides");

            // Help > Support MediaScout... only opens the support page: nothing is bought or unlocked.
            MenuItem help = WindowHost.Descendants<MenuItem>(window).First(m => ((m.Header as string) ?? string.Empty).Contains("Help", StringComparison.Ordinal));
            MenuItem? support = help.Items.OfType<MenuItem>().FirstOrDefault(m => ((m.Header as string) ?? string.Empty).Contains("Support MediaScout", StringComparison.Ordinal));
            Expect(support != null, "Help has Support MediaScout...");
            if (support != null)
            {
                Expect(support.Header is string header && !new[] { "Buy", "Purchase", "Unlock" }.Any(w => header.Contains(w, StringComparison.OrdinalIgnoreCase)), "the support menu item avoids Buy, Purchase and Unlock");
                List<string> opened = [];
                WebLinkHelper.Opener = opened.Add;
                try
                {
                    Expect(support.Command != null, "the support menu item is bound to a command");
                    support.Command?.Execute(support.CommandParameter);
                }
                finally
                {
                    WebLinkHelper.Opener = null;
                }

                Expect(opened.SequenceEqual([SupportLinks.Url]), "clicking Support MediaScout... opens only the support page (opened: " + string.Join(", ", opened) + ")");
            }

            // Strip - including Deep Strip - removes a show's metadata and artwork but must leave the overrides file, which
            // is the user's own setting and not metadata. Runs the real ViewModel command (files go to the Recycle Bin).
            GUITypes.TVShow stripped = tvShows.TVShows.First(t => t.FolderPath == withOverrides);
            foreach (string name in new[] { "tvshow.nfo", "series.xml", "folder.jpg", "folder1.jpg", "fanart.jpg", "banner.jpg", "backdrop.jpg" })
            {
                File.WriteAllText(Path.Combine(withOverrides, name), "x");
            }

            // Declining the Deep Strip question asks it once, in the agreed words, and deletes nothing.
            await tvShows.ConfirmAndStripTVShowsAsync([stripped], true, false);
            Expect(strippingAsked.SequenceEqual(["Are you sure you want to delete all Metadata and images for selected TV Shows? (Deep Strip)"]), "Strip asks for confirmation first (asked: " + string.Join(" | ", strippingAsked) + ")");
            Expect(File.Exists(Path.Combine(withOverrides, "tvshow.nfo")) && File.Exists(Path.Combine(withOverrides, "folder.jpg")), "answering No to Strip deletes nothing");

            await tvShows.StripMultipleTVCommand.ExecuteAsync((new System.Collections.ObjectModel.ObservableCollection<GUITypes.TVShow> { stripped }, true, false));
            await WindowHost.Settle(window);
            Expect(!File.Exists(Path.Combine(withOverrides, "tvshow.nfo")) && !File.Exists(Path.Combine(withOverrides, "folder.jpg")) && !File.Exists(Path.Combine(withOverrides, "folder1.jpg")),
                "Deep Strip removed the show's metadata and artwork (so the strip really ran)");
            Expect(File.Exists(TitleOverridesStore.GetPath(withOverrides)), "Deep Strip left the overrides file in place");
            stripped.RefreshOverrideStatus();
            Expect(stripped.OverrideStatus == TitleOverridesStore.Status.Active, "the show still has active overrides after Strip");

            // The Remove Poster / Backdrop / Banner menu items go to the Recycle Bin like Strip does (a test cannot read the bin, so
            // this checks the files leave the folder and that the commands still run).
            foreach (string name in new[] { "folder.jpg", "fanart.jpg", "backdrop.jpg", "banner.jpg" })
            {
                File.WriteAllText(Path.Combine(withOverrides, name), "x");
            }

            tvShows.RemoveSelectedTVPosterCommand.Execute(stripped);
            tvShows.RemoveSelectedTVBackdropCommand.Execute(stripped);
            tvShows.RemoveSelectedTVBannerCommand.Execute(stripped);
            Expect(new[] { "folder.jpg", "fanart.jpg", "backdrop.jpg", "banner.jpg" }.All(name => !File.Exists(Path.Combine(withOverrides, name))),
                "Remove Poster, Backdrop and Banner took the show's artwork out of its folder");

            string movieFolder = Path.Combine(root, "Heat (1995)");
            Directory.CreateDirectory(movieFolder);
            foreach (string name in new[] { "folder.jpg", "fanart.jpg", "backdrop.jpg" })
            {
                File.WriteAllText(Path.Combine(movieFolder, name), "x");
            }

            GUITypes.Movie heat = new(movieFolder, "Heat (1995)", false);
            movies.RemoveMoviePosterCommand.Execute(heat);
            movies.RemoveMovieBackdropCommand.Execute(heat);
            Expect(new[] { "folder.jpg", "fanart.jpg", "backdrop.jpg" }.All(name => !File.Exists(Path.Combine(movieFolder, name))),
                "Remove Poster and Backdrop took the movie's artwork out of its folder");

            failures.AddRange(host.BindingErrors.Skip(errorsBefore).Select(e => e.Trim())
                .Where(e => e.Length > 0 && !e.StartsWith("System.Windows.Data Error", StringComparison.Ordinal))
                .Select(e => $"MainWindow: {e}"));
            window.Hide(); // not Close(): MainWindow.Window_Closed shuts the Application down
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // The example labels under the naming-format boxes in Settings now go through NamingFormatter. Hosts the real
    // panels (they read the test process's own default settings, and only write them on lost focus, which never fires here).
    private static async Task CheckSettingsPanelExamples(WindowHost host, List<string> failures)
    {
        int errorsBefore = host.BindingErrors.Count;
        // The Settings dialog gives each panel its view model; these read the application's default settings from memory.
        SettingsTVShowsPanel tv = new() { DataContext = new TVShowsSettingsViewModel(SettingsDefaults.CreateStore(), new WeakReferenceMessenger(), new FakeSettingsInteraction()) };
        SettingsMoviesPanel movies = new() { DataContext = new MoviesSettingsViewModel(SettingsDefaults.CreateStore(), new WeakReferenceMessenger(), new FakeSettingsInteraction()) };
        StackPanel stack = new() { Children = { tv, movies } };
        PanelHostWindow window = new() { Content = new ScrollViewer { Content = stack }, Width = 900, Height = 900 };
        window.Show();
        await WindowHost.Settle(window);

        void Expect(string label, string expected, string when)
        {
            string actual = ((FrameworkElement)(label.StartsWith("lblMovie", StringComparison.Ordinal) ? movies : tv)).FindName(label) is ContentControl c ? c.Content?.ToString() ?? string.Empty : "<missing>";
            if (actual != expected)
            {
                failures.Add($"Settings examples: {label} {when}: expected \"{expected}\" but was \"{actual}\"");
            }
        }

        void Type(UserControl panel, string box, string text) => ((TextBox)panel.FindName(box)).Text = text;

        Type(tv, "txtTVFolderRenameFormat", "{0} ({1})");
        Type(tv, "txtSeasonNameFormat", "Season {1} ({2})");
        Type(tv, "txtSpecialNameFormat", "Specials ({2}-{3})");
        Type(tv, "txtTVRenameFormat", "{0} - {1}x{3} - {2}");
        Type(movies, "txtMovieFolderRenameFormat", "{0} ({1})");
        Type(movies, "txtMovieFileRenameFormat", "{0} {2}");
        await WindowHost.Settle(window);

        Expect("lblTVFolderRenameExample", "Series Name (2010)", "with {0} ({1})");
        Expect("lblSeasonNameFormatExample", "Season 1 (2010)", "with Season {1} ({2}) (default season padding is 0)");
        Expect("lblSpecialNameFormatExample", "Specials (2010-2011)", "with Specials ({2}-{3})");
        Expect("lblTVRenameExample", "Series Name - 1x03 - Episode Name.ext", "with the default file format (season padding 0, episode padding 2)");
        Expect("lblMovieFolderRenameExample", "Movie Name (2009)", "with {0} ({1})");
        Expect("lblMovieFileRenameExample", "Movie Name 1080p.ext", "with {0} {2}");

        Type(tv, "txtTVFolderRenameFormat", "{0 (");
        Type(tv, "txtSeasonNameFormat", "Season {1");
        await WindowHost.Settle(window);
        Expect("lblTVFolderRenameExample", "invalid", "with a broken format");
        Expect("lblSeasonNameFormatExample", "invalid", "with a broken season format");

        WindowHost.CaptureIfRequested(window, "SettingsPanels_NamingExamples");
        failures.AddRange(host.BindingErrors.Skip(errorsBefore).Where(e => e.Length > 0).Select(e => $"Settings examples: {e.Trim()}"));
        window.Close();
    }

    // The Settings dialog opens at 960 x 800 (to fit an 816 high work area); its tab strip, margins and Close row leave the panel about 780 x 735. The TV Shows panel
    // (the tallest) must fit that without a vertical scrollbar, and the Processing Options must flow into three columns.
    private static async Task CheckSettingsPanelsFitTheDialog(WindowHost host, List<string> failures)
    {
        int errorsBefore = host.BindingErrors.Count;
        foreach ((string name, UserControl panel, string options, int expectedHeightColumns) in new (string, UserControl, string, int)[]
        {
            ("TV Shows", new SettingsTVShowsPanel { DataContext = new TVShowsSettingsViewModel(SettingsDefaults.CreateStore(), new WeakReferenceMessenger(), new FakeSettingsInteraction()) }, "gbTVProcessingOptions", 5),
            ("Movies", new SettingsMoviesPanel { DataContext = new MoviesSettingsViewModel(SettingsDefaults.CreateStore(), new WeakReferenceMessenger(), new FakeSettingsInteraction()) }, "gbMovieProcessingOptions", 4),
        })
        {
            PanelHostWindow window = new() { Content = panel, Width = 780, Height = 735 };
            window.Show();
            await WindowHost.Settle(window);

            ScrollViewer scroll = (ScrollViewer)panel.Content;
            if (scroll.ScrollableHeight > 0)
            {
                failures.Add($"Settings fit: the {name} panel needs {scroll.ScrollableHeight:F0}px of vertical scrolling at the dialog's default size");
            }

            ColumnFlowPanel flow = (ColumnFlowPanel)((GroupBox)panel.FindName(options)).Content;
            int[] sizes = ColumnFlowPanel.ColumnSizes(flow.Children.Count, flow.Columns);
            if (flow.Columns != 3 || sizes.Max() != expectedHeightColumns || sizes.Min() < sizes.Max() - 1)
            {
                failures.Add($"Settings fit: the {name} Processing Options are not balanced across 3 columns ({string.Join('/', sizes)})");
            }

            WindowHost.CaptureIfRequested(window, "SettingsPanelFit_" + name.Replace(" ", string.Empty));
            window.Close();
        }

        failures.AddRange(host.BindingErrors.Skip(errorsBefore).Where(e => e.Trim().Length > 0).Select(e => $"Settings fit: {e.Trim()}"));
    }

    // The Settings dialog itself is not opened here (it needs the real MainWindow and syncs the live settings backup on close), so
    // this lays the same ten panels out in the same left-hand tab strip, on the app's own window background and with the dialog's own
    // view models over an in-memory store, and captures every tab at the dialog's default size and at its minimum width (to see
    // clipping). Bindings are checked like everywhere else; the pictures are only written when MEDIASCOUT_UI_SHOTS is set.
    private static readonly (string Header, Func<SettingsDialogViewModel, object> ViewModel, Func<UserControl> Panel)[] SettingsTabs =
    [
        ("General", d => d.General, () => new SettingsGeneralPanel()),
        ("Metadata", d => d.Metadata, () => new SettingsMetadataPanel()),
        ("Movies", d => d.Movies, () => new SettingsMoviesPanel()),
        ("TV Shows", d => d.TVShows, () => new SettingsTVShowsPanel()),
        ("Folder Monitoring", d => d.FolderMonitoring, () => new SettingsFolderMonitoringPanel()),
        ("Service Authentication", d => d.ServiceAuthentication, () => new SettingsServiceAuthenticationPanel()),
        ("Subtitles", d => d.Subtitles, () => new SettingsSubtitlesPanel()),
        ("Cache", d => d.Cache, () => new SettingsCachePanel()),
        ("Transcript", d => d.Transcript, () => new SettingsTranscriptPanel()),
        ("Presets", d => d.Presets, () => new SettingsPresetsPanel()),
    ];

    private static async Task CheckSettingsDialogTabsRender(WindowHost host, List<string> failures)
    {
        int errorsBefore = host.BindingErrors.Count;
        foreach ((string size, double width, double height) in new[] { ("", 960.0, 800.0), ("_MinWidth", 860.0, 580.0) })
        {
            SettingsDialogViewModel dialog = new(SettingsDefaults.CreateStore(), new WeakReferenceMessenger(), new FakeSettingsHost(), new FakeSettingsInteraction(),
                new FakeCredentialTester(), new FakePresetService(), () => { });
            TabControl tabs = new() { TabStripPlacement = Dock.Left, Style = (Style)Application.Current.FindResource("AppLeftTabControlStyle") };
            foreach ((string header, Func<SettingsDialogViewModel, object> viewModel, Func<UserControl> panel) in SettingsTabs)
            {
                UserControl content = panel();
                content.DataContext = viewModel(dialog);
                tabs.Items.Add(new TabItem
                {
                    Header = header,
                    Content = content,
                    Style = (Style)Application.Current.FindResource("AppSettingsTabItemStyle"),
                });
            }

            PanelHostWindow window = new()
            {
                Width = width,
                Height = height,
                Background = (System.Windows.Media.Brush)Application.Current.FindResource("AppWindowBackgroundBrush"),
                Content = new Grid { Margin = new Thickness(10), Children = { tabs } },
            };
            window.Show();
            foreach (TabItem tab in tabs.Items)
            {
                tab.IsSelected = true;
                await WindowHost.Settle(window);
                WindowHost.CaptureIfRequested(window, $"SettingsDialog{size}_{((string)tab.Header).Replace(" ", string.Empty)}");
                failures.AddRange(JustifiedTextBoxes(window).Select(box => $"Settings dialog tab {tab.Header}: text box '{box}' justifies its text"));
            }

            window.Close();
        }

        failures.AddRange(host.BindingErrors.Skip(errorsBefore).Where(e => e.Trim().Length > 0).Select(e => $"Settings dialog tabs: {e.Trim()}"));
    }

    // The app's own message box (AppMessageBox): for every button set the right buttons exist with their automation ids, the default
    // one is focused, clicking each returns its MessageBoxResult, and every icon renders. Windows are shown non-modally here so the
    // test can click; the real call path (ShowDialog) is covered by the FlaUI suite.
    private static async Task CheckAppMessageBox(WindowHost host, List<string> failures)
    {
        (MessageBoxButton Button, string[] Expected)[] sets =
        [
            (MessageBoxButton.OK, ["OK"]),
            (MessageBoxButton.OKCancel, ["OK", "Cancel"]),
            (MessageBoxButton.YesNo, ["Yes", "No"]),
            (MessageBoxButton.YesNoCancel, ["Yes", "No", "Cancel"]),
        ];

        foreach ((MessageBoxButton button, string[] expected) in sets)
        {
            foreach (string pressed in expected)
            {
                int before = host.BindingErrors.Count;
                string label = $"AppMessageBox {button} -> {pressed}";
                AppMessageBoxWindow window = new("Line one\nLine two", MessageCaptions.Error, button, MessageBoxImage.Warning, MessageBoxResult.None, MessageBoxOptions.None);
                try
                {
                    window.Show();
                    await WindowHost.Settle(window);
                    if (window.Title != MessageCaptions.Error)
                    {
                        failures.Add($"{label}: title was '{window.Title}'");
                    }

                    StackPanel buttons = (StackPanel)window.FindName("pnlButtons");
                    string[] ids = [.. buttons.Children.OfType<Button>().Select(b => System.Windows.Automation.AutomationProperties.GetAutomationId(b))];
                    if (!ids.SequenceEqual(expected.Select(e => "MessageBox." + e)))
                    {
                        failures.Add($"{label}: buttons were {string.Join(",", ids)}");
                    }

                    if (buttons.Children.OfType<Button>().Count(b => b.IsDefault) != 1 || !buttons.Children.OfType<Button>().First().IsDefault)
                    {
                        failures.Add($"{label}: first button should be the default when none is requested");
                    }

                    failures.AddRange(host.BindingErrors.Skip(before).Where(e => e.Length > 0).Select(e => $"{label}: {e.Trim()}"));
                    buttons.Children.OfType<Button>().Single(b => System.Windows.Automation.AutomationProperties.GetAutomationId(b) == "MessageBox." + pressed).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    if (window.Result.ToString() != pressed)
                    {
                        failures.Add($"{label}: result was {window.Result}");
                    }
                }
                finally
                {
                    window.Close();
                }
            }
        }

        foreach (MessageBoxImage icon in new[] { MessageBoxImage.None, MessageBoxImage.Information, MessageBoxImage.Question, MessageBoxImage.Warning, MessageBoxImage.Error })
        {
            AppMessageBoxWindow window = new("A message that is long enough to wrap onto a second line so the layout can be checked in the screenshot.", MessageCaptions.Strip, MessageBoxButton.YesNo, icon, MessageBoxResult.No, MessageBoxOptions.None);
            window.Show();
            await WindowHost.Settle(window);
            WindowHost.CaptureIfRequested(window, "AppMessageBox_" + icon);
            ((StackPanel)window.FindName("pnlButtons")).Children.OfType<Button>().Last().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (window.Result != MessageBoxResult.No)
            {
                failures.Add($"AppMessageBox {icon}: explicit default No click returned {window.Result}");
            }

            window.Close();
        }

        // Esc and the close box: a Yes/No box cannot be dismissed without answering; an OK/Cancel-style box returns Cancel (OK for OK-only).
        foreach ((MessageBoxButton button, MessageBoxResult expected) in new[]
        {
            (MessageBoxButton.YesNo, MessageBoxResult.None),
            (MessageBoxButton.OK, MessageBoxResult.OK),
            (MessageBoxButton.OKCancel, MessageBoxResult.Cancel),
            (MessageBoxButton.YesNoCancel, MessageBoxResult.Cancel),
        })
        {
            foreach (bool useEscape in new[] { true, false })
            {
                string label = $"AppMessageBox {button} via {(useEscape ? "Esc" : "close box")}";
                AppMessageBoxWindow window = new("x", MessageCaptions.Strip, button, MessageBoxImage.Warning, MessageBoxResult.None, MessageBoxOptions.None);
                window.Show();
                await WindowHost.Settle(window);
                if (useEscape)
                {
                    window.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, PresentationSource.FromVisual(window), 0, System.Windows.Input.Key.Escape) { RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent });
                }
                else
                {
                    window.Close();
                }

                bool stillOpen = window.IsVisible;
                if (stillOpen != (expected == MessageBoxResult.None))
                {
                    failures.Add($"{label}: window open afterwards = {stillOpen}");
                }

                if (window.Result != expected)
                {
                    failures.Add($"{label}: result was {window.Result}, expected {expected}");
                }

                if (stillOpen)
                {
                    ((StackPanel)window.FindName("pnlButtons")).Children.OfType<Button>().Last().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
            }
        }

        // From a worker thread (the overwrite prompt in FileSystemHelper.MoveFile runs on one) the box is shown on the UI thread.
        Task<MessageBoxResult> fromWorker = Task.Run(() => AppMessageBox.Show("x", MessageCaptions.OverwriteFile, MessageBoxButton.YesNo, MessageBoxImage.Question));
        AppMessageBoxWindow? shown = null;
        for (int i = 0; i < 100 && shown == null; i++)
        {
            await Task.Delay(50);
            shown = Application.Current.Windows.OfType<AppMessageBoxWindow>().FirstOrDefault(w => w.Title == MessageCaptions.OverwriteFile);
        }

        if (shown == null)
        {
            failures.Add("AppMessageBox from a worker thread: no box appeared on the UI thread");
        }
        else
        {
            ((StackPanel)shown.FindName("pnlButtons")).Children.OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (await Task.WhenAny(fromWorker, Task.Delay(5000)) != fromWorker || fromWorker.Result != MessageBoxResult.Yes)
            {
                failures.Add("AppMessageBox from a worker thread did not return Yes to the worker");
            }
        }

        // The optional tick box ("Don't ask again"): hidden unless asked for, unticked to start with, and reported when ticked.
        {
            int before = host.BindingErrors.Count;
            AppMessageBoxWindow plain = new("x", MessageCaptions.Presets, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No, MessageBoxOptions.None);
            if (((CheckBox)plain.FindName("chkOption")).Visibility == Visibility.Visible)
            {
                failures.Add("AppMessageBox without a tick box shows one");
            }

            plain.Close();

            AppMessageBoxWindow window = new("Replace the preset \"Mine\" with your current settings?\n\n1 setting differs: SilentMode.", MessageCaptions.Presets, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No, MessageBoxOptions.None, "Don't ask again");
            window.Show();
            await WindowHost.Settle(window);
            WindowHost.CaptureIfRequested(window, "AppMessageBox_DontAskAgain");
            CheckBox check = (CheckBox)window.FindName("chkOption");
            if (check.Visibility != Visibility.Visible || (string)check.Content != "Don't ask again" || window.IsCheckBoxChecked)
            {
                failures.Add($"AppMessageBox tick box: visible={check.Visibility}, label='{check.Content}', ticked={window.IsCheckBoxChecked} at the start");
            }

            check.IsChecked = true;
            ((StackPanel)window.FindName("pnlButtons")).Children.OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (window.Result != MessageBoxResult.Yes || !window.IsCheckBoxChecked)
            {
                failures.Add($"AppMessageBox tick box: result {window.Result}, ticked={window.IsCheckBoxChecked} after ticking and Yes");
            }

            failures.AddRange(host.BindingErrors.Skip(before).Where(e => e.Length > 0).Select(e => $"AppMessageBox tick box: {e.Trim()}"));
            window.Close();
        }

        // The test hook answers without a window, and can answer the tick box too.
        AppMessageBox.Handler = r =>
        {
            r.CheckBoxChecked = r.CheckBoxText != null;
            return r.Button == MessageBoxButton.YesNo ? MessageBoxResult.Yes : MessageBoxResult.OK;
        };
        try
        {
            if (AppMessageBox.Show("x", MessageCaptions.Confirm, MessageBoxButton.YesNo) != MessageBoxResult.Yes)
            {
                failures.Add("AppMessageBox.Handler was not used");
            }

            if (AppMessageBox.Show(null, "x", MessageCaptions.Presets, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No, "Don't ask again", out bool ticked) != MessageBoxResult.Yes || !ticked)
            {
                failures.Add("AppMessageBox.Handler did not answer the tick box");
            }
        }
        finally
        {
            AppMessageBox.Handler = null;
        }
    }

    private static async Task Guard(List<string> failures, string name, Func<Task> check)
    {
        try
        {
            await check();
        }
        catch (Exception ex)
        {
            failures.Add($"{name}: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private static async Task Check(WindowHost host, List<string> failures, string name, Func<Window> create, bool checkTextBoxAlignment = false, bool detectClipping = false)
    {
        int before = host.BindingErrors.Count;
        Window? window = null;
        try
        {
            window = create();
            window.Show();
            await WindowHost.Settle(window);
            WindowHost.CaptureIfRequested(window, name);
            if (checkTextBoxAlignment)
            {
                failures.AddRange(JustifiedTextBoxes(window).Select(box => $"{name}: text box '{box}' justifies its text"));
            }

            failures.AddRange(DataGridsWithoutGridLines(window).Select(grid => $"{name}: data grid '{grid}' has no grid lines (use AppDialogDataGridStyle / AppLightDataGridStyle)"));
            if (detectClipping)
            {
                failures.AddRange(ClipDetector.Find(window).Select(clip => $"{name}: {clip}"));
            }

            failures.AddRange(host.BindingErrors.Skip(before).Where(e => e.Length > 0).Select(e => $"{name}: {e.Trim()}"));
        }
        catch (Exception ex)
        {
            failures.Add($"{name}: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            window?.Close();
        }
    }

    private static Window CreateDialog(string name) => name switch
    {
        nameof(AboutDialog) => new AboutDialog(isSplash: false),
        nameof(CreditsDialog) => new CreditsDialog(),
        nameof(SavePresetAsDialog) => CreateSavePresetAsWithDescription(),
        nameof(OpenPresetDialog) => new OpenPresetDialog([new Preset { Name = "Default", Description = "Organize only", FileName = "01_Default.json" }, new Preset { Name = "Mine", Description = "My movie, season and episode naming", FileName = "Mine.json" }], null),
        nameof(PromptForSearchTermDialog) => new PromptForSearchTermDialog("Movie", "Alien", "1979", forced: false, skip: true, isMovieSearch: true),
        nameof(SelectResultDialog) => new SelectResultDialog("Movie", null, isMovieSelection: true, canUserSkip: true),
        nameof(SubtitleSelectionDialog) => new SubtitleSelectionDialog("Alien", []),
        nameof(TitleSelectionDialog) => new TitleSelectionDialog(new MovieXML { Title = "Alien" }),
        nameof(TitleOverridesDialog) + "TV" => new TitleOverridesDialog("The Bridge", Path.Combine(Path.GetTempPath(), "MediaScoutUiTests"), "42", isTv: true,
            new NamingPreviewSample { Title = "The Bridge (2011)", Year = "2011", SeasonNumber = 4, SeasonStartYear = "2018", SeasonEndYear = "2018", YearsApproximate = true }),
        nameof(TitleOverridesDialog) + "Movie" => new TitleOverridesDialog("Heat", Path.Combine(Path.GetTempPath(), "MediaScoutUiTests"), "7", isTv: false,
            new NamingPreviewSample { Title = "Heat", Year = "1995" }),
        nameof(FoldersDialog) + "Movies" => new FoldersDialog(isMovieFoldersDialog: true),
        nameof(FoldersDialog) + "TV" => new FoldersDialog(isMovieFoldersDialog: false),
        nameof(MetadataServicesDialog) => new MetadataServicesDialog(
            FakeService.Create<ITMDBMetadataService>(("get_Version", "3"), ("get_BuiltAgainstApiVersion", "3.0.0"),
                ("GetLatestApiSpecVersionAsync", Task.FromResult(MediaScout.MetadataService.Common.ApiSpecVersionInfo.Succeeded("3.1.2", DateTimeOffset.Now)))),
            FakeService.Create<ITVDBMetadataService>(("get_Version", "4"), ("get_BuiltAgainstApiVersion", "4.7.0"),
                ("GetLatestApiSpecVersionAsync", Task.FromResult(MediaScout.MetadataService.Common.ApiSpecVersionInfo.Succeeded("4.7.0", DateTimeOffset.Now))))),
        nameof(SubtitleManagementDialog) => new SubtitleManagementDialog(
            new TranscriptContext(TranscriptMediaType.Movie, "Alien"), Path.Combine(Path.GetTempPath(), "MediaScoutUiTests", "Alien.mkv"),
            Path.Combine(Path.GetTempPath(), "MediaScoutUiTests"), [".srt"], isUsingCustomFolder: false, new WeakReferenceMessenger()),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    private static Window CreateBuiltOnlyDialog(string name) => name switch
    {
        nameof(ChangeImageDialog) => new ChangeImageDialog(Path.GetTempPath(), "1", isMovie: true, 1, isPosterDialog: true, FakeService.Create<IPosterListService>(), FakeService.Create<IDialogService>()),
        nameof(ChangePersonImageDialog) => new ChangePersonImageDialog("1", "Actor", "1", isMovieActor: true, FakeService.Create<ITMDBMetadataService>(), FakeService.Create<ITVDBMetadataService>(), FakeService.Create<IDialogService>()),
        nameof(ChangeTVBannerDialog) => new ChangeTVBannerDialog("1", FakeService.Create<IPosterListService>()),
        nameof(ProcessAllMoviesDialog) => new ProcessAllMoviesDialog([], "en", FakeService.Create<ITMDBMetadataService>()),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    // The About dialog's artwork is 249 x 349 with the licence band drawn over a stretchable strip, so at the normal text size the window is
    // exactly the artwork's size (also in the start-up splash, which hides the OK button and links), and bigger text makes it taller
    // instead of overflowing the band.
    private static async Task CheckAboutDialogGrowsWithItsText(List<string> failures)
    {
        const double artworkHeight = 349;
        AboutDialog about = new(isSplash: false);
        AboutDialog splash = new(isSplash: true);
        try
        {
            about.Show();
            splash.Show();
            await WindowHost.Settle(about);
            await WindowHost.Settle(splash);
            WindowHost.CaptureIfRequested(about, "About");
            WindowHost.CaptureIfRequested(splash, "AboutSplash");
            if (Math.Abs(about.ActualHeight - artworkHeight) > 1.5 || Math.Abs(splash.ActualHeight - artworkHeight) > 1.5)
            {
                failures.Add($"About: expected both windows to be {artworkHeight} high at the normal text size, but the dialog is {about.ActualHeight:F1} and the splash {splash.ActualHeight:F1}");
            }

            TextBlock license = (TextBlock)about.FindName("txtLicense");
            license.FontSize = 15;
            license.Text += " Thank you for using MediaScout, and for all the feedback; it makes the app better.";
            await WindowHost.Settle(about);
            WindowHost.CaptureIfRequested(about, "AboutLargeText");
            if (about.ActualHeight < artworkHeight + 40)
            {
                failures.Add($"About: larger licence text should make the dialog taller than {artworkHeight}, but it is {about.ActualHeight:F1}");
            }
        }
        finally
        {
            about.Close();
            splash.Close();
        }
    }

    // The first-run wizard's three pages (Folders, Metadata, API Keys), shown in the real wizard window one after another. Nothing is
    // saved: only Back is clicked, and the pages' Next / Finish handlers (which write settings) are never invoked. Checks for binding
    // errors, renders each page, and that: the classic navigation bar is hidden; each page's heading is readable against the window
    // (it was white on white); the first page has no Back button and the other two have one that returns to the previous page.
    private static async Task CheckFirstRunWizardPages(WindowHost host, List<string> failures)
    {
        int errorsBefore = host.BindingErrors.Count;
        MediaScout.Wizard.Wizard wizard = new();

        static double Luminance(System.Windows.Media.Color c)
        {
            static double Channel(byte v)
            {
                double s = v / 255.0;
                return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
            }

            return (0.2126 * Channel(c.R)) + (0.7152 * Channel(c.G)) + (0.0722 * Channel(c.B));
        }

        static double Contrast(System.Windows.Media.Color a, System.Windows.Media.Color b)
        {
            double la = Luminance(a), lb = Luminance(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        async Task<Page> ShowPage(Page? page, string capture)
        {
            if (page != null)
            {
                wizard.Navigate(page);
            }

            await Task.Delay(400);
            await WindowHost.Settle(wizard);
            WindowHost.CaptureIfRequested(wizard, capture);
            failures.AddRange(ClipDetector.Find(wizard).Select(clip => $"Wizard {capture}: {clip}"));
            return wizard.Content as Page ?? throw new InvalidOperationException($"The wizard is not showing a page for {capture}");
        }

        void CheckHeading(Page page, string name)
        {
            System.Windows.Media.Color background = ((System.Windows.Media.SolidColorBrush)wizard.Background).Color;
            if (page.FindName("HeaderLabel") is not Label { Foreground: System.Windows.Media.SolidColorBrush text })
            {
                failures.Add($"Wizard {name}: the page has no HeaderLabel");
            }
            else if (Contrast(text.Color, background) < 3)
            {
                failures.Add($"Wizard {name}: the heading is hard to read ({text.Color} on {background})");
            }
        }

        void CheckBack(Page page, string name, bool expected)
        {
            if ((page.FindName("BackButton") != null) != expected)
            {
                failures.Add($"Wizard {name}: expected {(expected ? "a" : "no")} Back button");
            }
        }

        try
        {
            wizard.Show();
            if (wizard.ShowsNavigationUI)
            {
                failures.Add("Wizard: the classic back/forward bar should be hidden (each page has its own Back button)");
            }

            Page folders = await ShowPage(null, "WizardFolders");
            CheckHeading(folders, "Folders");
            CheckBack(folders, "Folders", expected: false);

            Page metadata = await ShowPage(new MediaScout.Wizard.Metadata(), "WizardMetadata");
            CheckHeading(metadata, "Metadata");
            CheckBack(metadata, "Metadata", expected: true);

            Page keys = await ShowPage(new MediaScout.Wizard.ApiKeys(), "WizardApiKeys");
            CheckHeading(keys, "API Keys");
            CheckBack(keys, "API Keys", expected: true);

            if (keys.FindName("BackButton") is Button backFromKeys)
            {
                backFromKeys.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(400);
                if (wizard.Content is not MediaScout.Wizard.Metadata)
                {
                    failures.Add($"Wizard: Back on the API Keys page should return to Metadata but shows {wizard.Content?.GetType().Name}");
                }
                else if (((Page)wizard.Content).FindName("BackButton") is Button backFromMetadata)
                {
                    backFromMetadata.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await Task.Delay(400);
                    if (wizard.Content is not MediaScout.Wizard.Folders)
                    {
                        failures.Add($"Wizard: Back on the Metadata page should return to Folders but shows {wizard.Content?.GetType().Name}");
                    }
                }
            }
        }
        finally
        {
            wizard.Close();
        }

        failures.AddRange(host.BindingErrors.Skip(errorsBefore).Where(e => e.Trim().Length > 0).Select(e => $"Wizard: {e.Trim()}"));
    }

    // A disabled button keeps the button's dark face with muted text and a muted border. The classic WPF button template the app's
    // buttons are drawn with would otherwise turn it into a light grey box (#F4F4F4) that looked wrong on the app's dark buttons.
    private static async Task CheckDisabledButtonsStayDark(List<string> failures)
    {
        Button Make(string style, bool enabled) => new()
        {
            Content = "Button",
            Style = (Style)Application.Current.FindResource(style),
            IsEnabled = enabled,
            Margin = new Thickness(6),
            Width = 150,
        };

        Button[] buttons =
        [
            Make("AppButtonStyle", true), Make("AppButtonStyle", false),
            Make("AppDialogButtonStyle", false), Make("AppClearOpenButtonStyle", false),
        ];
        PanelHostWindow window = new()
        {
            Content = new StackPanel { Children = { buttons[0], buttons[1], buttons[2], buttons[3] } },
            Width = 190,
            Height = 200,
            Background = (System.Windows.Media.Brush)Application.Current.FindResource("AppWindowBackgroundBrush"),
        };
        try
        {
            window.Show();
            await WindowHost.Settle(window);
            WindowHost.CaptureIfRequested(window, "ButtonStates");
            foreach (Button button in buttons)
            {
                button.ApplyTemplate();
                Border? face = button.Template.FindName("border", button) as Border;
                if (face?.Background is not System.Windows.Media.SolidColorBrush { Color: { R: < 0x60, G: < 0x60, B: < 0x60 } })
                {
                    failures.Add($"Button ({(button.IsEnabled ? "enabled" : "disabled")}, {button.Style.TargetType.Name}): the button face should stay dark but is {face?.Background}");
                }
            }
        }
        finally
        {
            window.Close();
        }
    }

    // The Metadata Services dialog sizes to its content, so both service cards (and both Refresh buttons) show without scrolling.
    private static async Task CheckMetadataServicesDialogShowsBothCards(List<string> failures)
    {
        MetadataServicesDialog dialog = (MetadataServicesDialog)CreateDialog(nameof(MetadataServicesDialog));
        try
        {
            dialog.Show();
            await WindowHost.Settle(dialog);
            ScrollViewer scroll = (ScrollViewer)dialog.FindName("scrollServices");
            List<Button> refresh = [];
            void Collect(DependencyObject node)
            {
                if (node is Button { Content: "Refresh" } button)
                {
                    refresh.Add(button);
                }

                for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(node); i++)
                {
                    Collect(System.Windows.Media.VisualTreeHelper.GetChild(node, i));
                }
            }

            Collect(dialog);
            if (scroll.ScrollableHeight > 0)
            {
                failures.Add($"Metadata Services: the cards need {scroll.ScrollableHeight:F0}px of scrolling at the dialog's normal size");
            }

            string[] names = [.. refresh.Select(b => System.Windows.Automation.AutomationProperties.GetName(b))];
            if (!names.SequenceEqual(["Refresh TMDb", "Refresh TVDB"]))
            {
                failures.Add($"Metadata Services: expected Refresh buttons named 'Refresh TMDb' and 'Refresh TVDB' but found [{string.Join(", ", names)}]");
            }
        }
        finally
        {
            dialog.Close();
        }
    }

    // Help > About opens the dialog with the main window as its owner, and it must appear centred on that window (the start-up splash
    // overrides this with CenterScreen in code).
    private static async Task CheckAboutDialogCentersOnItsOwner(List<string> failures)
    {
        PanelHostWindow owner = new() { Left = 120, Top = 90, Width = 700, Height = 500, WindowStartupLocation = WindowStartupLocation.Manual };
        owner.Show();
        await WindowHost.Settle(owner);
        AboutDialog about = new(isSplash: false) { Owner = owner };
        try
        {
            about.Show();
            await WindowHost.Settle(about);
            double offsetX = Math.Abs((about.Left + about.ActualWidth / 2) - (owner.Left + owner.ActualWidth / 2));
            double offsetY = Math.Abs((about.Top + about.ActualHeight / 2) - (owner.Top + owner.ActualHeight / 2));
            if (offsetX > 1.5 || offsetY > 1.5)
            {
                failures.Add($"About: the dialog should be centred on its owner but is off by {offsetX:F1} x {offsetY:F1}");
            }
        }
        finally
        {
            about.Close();
            owner.Close();
        }
    }

    // A wrapped description, so the render shows the words evenly spaced rather than justified.
    private static SavePresetAsDialog CreateSavePresetAsWithDescription()
    {
        SavePresetAsDialog dialog = new(["Existing"]);
        dialog.Loaded += (_, _) => ((TextBox)dialog.FindName("txtDescription")).Text = "My movie, season and episode naming I use in Kodi with no artwork or metadata downloads";
        return dialog;
    }

    // WPF-UI's TextBox style sets HorizontalContentAlignment="Stretch", which WPF draws as justified wrapped text (wide gaps between
    // words) even though TextAlignment reads Left; the app's TextBox style sets it back to Left. Lists the name of every text box under
    // the element that would still justify, so a text box that bypasses that style is caught.
    private static IEnumerable<string> JustifiedTextBoxes(DependencyObject root)
    {
        if (root is TextBox { HorizontalContentAlignment: HorizontalAlignment.Stretch } or TextBox { TextAlignment: TextAlignment.Justify })
        {
            string name = ((TextBox)root).Name;
            yield return string.IsNullOrEmpty(name) ? "(unnamed)" : name;
        }

        int count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            foreach (string found in JustifiedTextBoxes(System.Windows.Media.VisualTreeHelper.GetChild(root, i)))
            {
                yield return found;
            }
        }
    }

    // Every data grid shares one look - faint rules between rows and columns (AppGridBaseStyle and the styles built on it). Lists the name of
    // every grid under the element that shows no lines, so a grid added without one of those styles is caught.
    private static IEnumerable<string> DataGridsWithoutGridLines(DependencyObject root)
    {
        if (root is DataGrid grid && (grid.GridLinesVisibility == DataGridGridLinesVisibility.None || grid.HorizontalGridLinesBrush is null || grid.VerticalGridLinesBrush is null))
        {
            yield return string.IsNullOrEmpty(grid.Name) ? "(unnamed)" : grid.Name;
        }

        int count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            foreach (string found in DataGridsWithoutGridLines(System.Windows.Media.VisualTreeHelper.GetChild(root, i)))
            {
                yield return found;
            }
        }
    }

    private static Window CreateResultItemWindow()
    {
        string folder = Path.Combine(Path.GetTempPath(), "MediaScoutUiTests");
        Directory.CreateDirectory(folder);
        string poster = Path.Combine(folder, "poster.png");
        System.Windows.Media.Imaging.BitmapSource image = System.Windows.Media.Imaging.BitmapSource.Create(
            2, 3, 96, 96, System.Windows.Media.PixelFormats.Bgr32, null, new byte[2 * 3 * 4], 8);
        System.Windows.Media.Imaging.PngBitmapEncoder encoder = new();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
        using (FileStream stream = File.Create(poster))
        {
            encoder.Save(stream);
        }

        ProcessAllMoviesDialog dialog = new([], "en", FakeService.Create<ITMDBMetadataService>());
        MovieXML movie = new()
        {
            Title = "Alien",
            Year = "1979",
            PosterThumb = poster,
            Overview = "After a space merchant vessel receives an unknown transmission as a distress call, one of the crew is attacked by a mysterious life form and they soon realize that its life cycle has merely begun.",
        };
        SelectResultDialog selectDialog = new("Movie", null, isMovieSelection: true, canUserSkip: true);
        return new PanelHostWindow
        {
            Width = 520,
            Height = 440,
            Content = new StackPanel
            {
                Children =
                {
                    new ContentControl { Content = movie, ContentTemplate = (DataTemplate)dialog.Resources["dtSearchResultItem"] },
                    new ContentControl { Content = movie, ContentTemplate = (DataTemplate)selectDialog.Resources["searchResultTemplate"] },
                    // TVDB names a series "The Bridge (2011)", so the year must not be added a second time.
                    new ContentControl
                    {
                        Content = new MovieXML { Title = "The Bridge (2011)", Year = "2011", PosterThumb = poster, Overview = "A body is found on the bridge." },
                        ContentTemplate = (DataTemplate)selectDialog.Resources["searchResultTemplate"],
                    },
                },
            },
        };
    }

    private static SubtitleSelectionDialog CreateSubtitleSelectionWithRows()
    {
        static MediaScout.MetadataService.OpenSubtitles.Model.Subtitle Result(string language, string release, string uploader, int downloads, bool hash = false, bool hd = false, bool trusted = false) =>
            new()
            {
                Attributes = new MediaScout.MetadataService.OpenSubtitles.Model.SubtitleAttributes
                {
                    Language = language,
                    Release = release,
                    MovieHashMatch = hash,
                    Hd = hd,
                    FromTrusted = trusted,
                    DownloadCount = downloads,
                    Uploader = new MediaScout.MetadataService.OpenSubtitles.Model.SubtitleUploader { Name = uploader },
                },
            };

        return new SubtitleSelectionDialog("Alien",
        [
            Result("en", "Alien.1979.Directors.Cut.1080p.BluRay.x264.DTS-HD.MA.5.1-GROUP", "subtitlefan", 18234, hash: true, hd: true, trusted: true),
            Result("en", "Alien.1979.720p.WEB", "someone", 4120, hd: true),
            Result("fr", "Alien 1979 DVDRip", "anon", 310),
        ]);
    }

    private static ProcessAllMoviesDialog CreateProcessAllMoviesWithRows()
    {
        ProcessAllMoviesDialog dialog = new([], "en", FakeService.Create<ITMDBMetadataService>());
        string folder = Path.Combine(Path.GetTempPath(), "MediaScoutUiTests");
        Directory.CreateDirectory(folder);
        MovieXML[] alien = [new MovieXML { Title = "Alien", Year = "1979" }, new MovieXML { Title = "Aliens", Year = "1986" }];
        dialog.MovieSearchList.Add(new MoviesSearch(new Movie(folder, "Alien (1979)", false), alien));
        dialog.MovieSearchList.Add(new MoviesSearch(new Movie(folder, "Heat (1995)", false), [new MovieXML { Title = "Heat", Year = "1995" }]));
        dialog.MovieSearchList.Add(new MoviesSearch(new Movie(folder, "Unknown Film", false), []));
        return dialog;
    }

    private static UserControl CreateControl(string name) => name switch
    {
        nameof(GalleryViewModeSwitcher) => new GalleryViewModeSwitcher(),
        nameof(ImageUserControl) => new ImageUserControl(),
        nameof(RevealableSecretUserControl) => new RevealableSecretUserControl(),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    private static UserControl CreatePanel(string name) => name switch
    {
        nameof(MediaListPanel) => new MediaListPanel(),
        nameof(MovieDetailPanel) => new MovieDetailPanel(),
        nameof(MovieFilePanel) => new MovieFilePanel(),
        nameof(MovieListPanel) => new MovieListPanel(),
        nameof(TVShowDetailPanel) => new TVShowDetailPanel(),
        nameof(TVShowEpisodesPanel) => new TVShowEpisodesPanel(),
        nameof(TVShowListPanel) => new TVShowListPanel(),
        nameof(TVShowSeasonsPanel) => new TVShowSeasonsPanel(),
        nameof(TranscriptPanel) => new TranscriptPanel(),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };
}
