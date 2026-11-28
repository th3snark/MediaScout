using System.Text.Json;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Tools;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.UiTests;

// Takes the screenshots the website's documentation uses, from the real app over the scratch library, so they can be retaken
// after a UI change: set MEDIASCOUT_DOC_SHOTS to a folder and run this area (run-ui.ps1 DocScreenshots), then copy the PNGs to
// website/src/assets/docs/. Without the variable the test does nothing, so a full run does not slow down or write files.
// Only scratch data is shown: no keys, and no Settings tab that lists the scratch folder paths.
[Trait("Area", "DocScreenshots")]
public class DocScreenshotTests : TvTestBase
{
    public const string FolderVariable = "MEDIASCOUT_DOC_SHOTS";

    public DocScreenshotTests(AppFixture app) : base(app)
    {
    }

    private static string? Folder => Environment.GetEnvironmentVariable(FolderVariable) is { Length: > 0 } f ? f : null;

    private string Presets => Path.Combine(App.DataRoot, "Presets");

    // Renders just this window (PrintWindow), not a screen grab: a screen grab mixes the test process's DPI-scaled coordinates with
    // real pixels and catches anything on top (a menu, the mouse). The capture runs per-monitor DPI aware, so the sizes are real
    // pixels, and is cropped to the visible frame (GetWindowRect includes the invisible resize borders).
    // A box that would show a scratch folder path (it holds the Windows user name) is painted over with a neutral example,
    // so no screenshot on the website shows a real path.
    private static void Shoot(AutomationElement window, string name, params (string AutomationId, string Text)[] redactions)
    {
        Thread.Sleep(400); // let the window finish drawing
        Directory.CreateDirectory(Folder!);
        IntPtr hwnd = window.Properties.NativeWindowHandle.ValueOrDefault;
        IntPtr previous = SetThreadDpiAwarenessContext(new IntPtr(-4)); // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2
        try
        {
            GetWindowRect(hwnd, out Rect outer);
            if (DwmGetWindowAttribute(hwnd, 9 /* DWMWA_EXTENDED_FRAME_BOUNDS */, out Rect visible, System.Runtime.InteropServices.Marshal.SizeOf<Rect>()) != 0)
            {
                visible = outer;
            }

            using System.Drawing.Bitmap full = new(outer.Right - outer.Left, outer.Bottom - outer.Top);
            using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(full))
            {
                IntPtr dc = g.GetHdc();
                PrintWindow(hwnd, dc, 2 /* PW_RENDERFULLCONTENT */);
                g.ReleaseHdc(dc);
            }

            System.Drawing.Rectangle crop = new(visible.Left - outer.Left, visible.Top - outer.Top, visible.Right - visible.Left, visible.Bottom - visible.Top);
            using System.Drawing.Bitmap cropped = full.Clone(crop, full.PixelFormat);

            // Read here, while the thread is DPI aware, so UI Automation hands back real pixels like the capture.
            foreach ((string id, string text) in redactions)
            {
                if (window.FindFirstDescendant(c => c.ByAutomationId(id)) is not { } box)
                {
                    throw new InvalidOperationException($"No {id} to paint over in {name}");
                }

                System.Drawing.Rectangle r = box.BoundingRectangle;
                r.Offset(-visible.Left, -visible.Top);
                System.Drawing.Color background = cropped.GetPixel(r.Left + 6, r.Bottom - 6);
                using System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(cropped);
                using System.Drawing.SolidBrush fill = new(background);
                g.FillRectangle(fill, r);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                using System.Drawing.Font font = new("Segoe UI", 15f, System.Drawing.GraphicsUnit.Pixel);
                g.DrawString(text, font, System.Drawing.Brushes.White, r.Left + 10, r.Top + 6);
            }
            cropped.Save(Path.Combine(Folder!, name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
        }
        finally
        {
            SetThreadDpiAwarenessContext(previous);
        }
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out Rect value, int size);

    private void SelectTab(Window settings, string tab, string? readyId = null)
    {
        settings.FindFirstDescendant(c => c.ByControlType(ControlType.TabItem).And(c.ByName(tab)))!.AsTabItem().Select();
        if (readyId is null)
        {
            Thread.Sleep(600);
            return;
        }

        Wait(() => ById(settings, readyId) is not null, $"the {tab} tab");
    }

    [UiFact]
    public void TakeTheGuideScreenshots()
    {
        if (Folder is null)
        {
            return; // only when asked for (see the class comment)
        }

        ResetLibrary();

        // The Settings tour: every tab that shows no machine-specific path (Cache shows the cache folder, so it is left out).
        WithSettingsTab("General", "chkSilentMode", settings =>
        {
            Shoot(settings, "settings-general");
            SelectTab(settings, "Metadata");
            Shoot(settings, "settings-metadata");
            SelectTab(settings, "Movies", "lstMovieFolders");
            Shoot(settings, "settings-movies", ("lstMovieFolders", @"D:\Media\Movies"));
            SelectTab(settings, "TV Shows", "lstTVFolders");
            Shoot(settings, "settings-tv-shows", ("lstTVFolders", @"D:\Media\TV Shows"));
            SelectTab(settings, "Folder Monitoring");
            Shoot(settings, "settings-folder-monitoring");
            SelectTab(settings, "Transcript");
            Shoot(settings, "settings-transcript");
        });

        // The question Strip asks (answered No, so nothing is removed).
        ContextMenu(TestLibrary.Plain, "Strip");
        Window strip = App.FindWindowByTitle(MessageCaptions.Strip, TimeSpan.FromSeconds(5)) ?? throw new InvalidOperationException("Strip did not ask");
        Shoot(strip, "strip-confirm");
        Press(strip, "No");
        Wait(() => App.FindWindowByTitle(MessageCaptions.Strip, TimeSpan.FromMilliseconds(300)) is null, "the Strip question to close");

        // Manage Subtitles on a movie file with two subtitles beside it.
        MovieTab();
        string folder = Path.Combine(App.MovieFolder!, TestLibrary.MoviePlain);
        foreach (string name in new[] { "Brazil.1080p.en.srt", "Brazil.1080p.fr.forced.srt" })
        {
            File.WriteAllText(Path.Combine(folder, name), "1\n00:00:01,000 --> 00:00:02,000\nhello\n");
        }

        try
        {
            ReloadMovies();
            AutomationElement movie = WaitFor(() => MovieRow(TestLibrary.MoviePlain), "the movie row");
            movie.FindAllDescendants(c => c.ByControlType(ControlType.Text)).First(t => t.Name == TestLibrary.MoviePlain).DoubleClick();
            Wait(() => ById(Main, "lstMovieFiles") is not null, "the movie's files to be listed");
            ContextMenu("Brazil.1080p.mkv", "Manage Subtitles...");
            Window subtitles = Dialog(DialogNames.ManageSubtitlesTitle);
            Shoot(subtitles, "manage-subtitles");
            Press(subtitles, "Close");
        }
        finally
        {
            foreach (string name in new[] { "Brazil.1080p.en.srt", "Brazil.1080p.fr.forced.srt" })
            {
                File.Delete(Path.Combine(folder, name));
            }
        }
    }

    // This class drives the TV tab; these switch to the Movies tab for the one Movies screenshot.
    private void MovieTab()
    {
        Main.FindFirstDescendant(c => c.ByAutomationId("title").And(c.ByControlType(ControlType.Text)).And(c.ByName("Movies")))!.Click();
        Wait(() => Main.FindFirstDescendant(c => c.ByAutomationId("movieListPanel")) is not null, "the Movies tab");
    }

    private void ReloadMovies()
    {
        AutomationElement panel = Main.FindFirstDescendant(c => c.ByAutomationId("movieListPanel"))!;
        int before = Count(App.LogText(), "Loading Movies:");
        panel.FindFirstDescendant(c => c.ByAutomationId("btnReloadAll"))!.AsButton().Invoke();
        Wait(() => Count(App.LogText(), "Loading Movies:") > before, "the movie list to reload", 20);
    }

    private AutomationElement? MovieRow(string name)
    {
        foreach (AutomationElement text in Main.FindAllDescendants(c => c.ByControlType(ControlType.Text).And(c.ByName(name))))
        {
            AutomationElement? item = text;
            while (item is not null && item.ControlType != ControlType.ListItem && item.ControlType != ControlType.DataItem)
            {
                item = item.Parent;
            }

            if (item is not null)
            {
                return item;
            }
        }

        return null;
    }

    private static T WaitFor<T>(Func<T?> find, string what) where T : class =>
        Retry.WhileNull(find, TimeSpan.FromSeconds(8), TimeSpan.FromMilliseconds(200)).Result ?? throw new InvalidOperationException($"timed out waiting for {what}");

    private void SelectPreset(Window settings, string name)
    {
        ComboBox combo = ById(settings, "cboPresets")!.AsComboBox();
        combo.Expand();
        Thread.Sleep(400);
        AutomationElement item = Retry.WhileNull(() => App.Automation.GetDesktop().FindFirstDescendant(c => c.ByControlType(ControlType.ListItem).And(c.ByName(name))), TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(200)).Result
            ?? throw new InvalidOperationException($"Preset '{name}' is not in the drop-down");
        item.Click();
        Thread.Sleep(500);
    }

    // Presses whichever answer the preset question offers ("Yes" to go ahead, or "No" = discard when it asks to save first).
    private void Answer(string preferred)
    {
        Window? ask = App.FindWindowByTitle(MessageCaptions.Presets, TimeSpan.FromSeconds(2));
        if (ask is null)
        {
            return;
        }

        Press(ask, AllText(ask).Contains("Save them to", StringComparison.Ordinal) ? "No" : preferred);
        Wait(() => App.FindWindowByTitle(MessageCaptions.Presets, TimeSpan.FromMilliseconds(300)) is null, "the question to close");
        Thread.Sleep(400);
    }

    [UiFact]
    public void TakeTheDocumentationScreenshots()
    {
        if (Folder is null)
        {
            return; // only when asked for (see the class comment)
        }

        ResetLibrary();
        ScriptShows();

        // The main window: a processed show selected, its seasons and details showing.
        WithKodiMetadata(() => ProcessShows(TestLibrary.Plain));
        SelectRow(TestLibrary.Plain);
        Shoot(Main, "main-window");

        // Naming Overrides for a show that has some.
        ContextMenu(TestLibrary.WithOverrides, "Naming Overrides...");
        Window overrides = Dialog(DialogNames.NamingOverridesTitle);
        Shoot(overrides, "naming-overrides");
        Press(overrides, "Cancel");
        Wait(() => App.FindWindowByTitle(DialogNames.NamingOverridesTitle, TimeSpan.FromMilliseconds(300)) is null, "the overrides dialog to close");

        // A preset of the user's own, opened, then a setting changed so it reads "(modified)" and Save has something to ask about.
        string original = App.SavedSetting("SeasonNameFormat") ?? "{0} - Season {1}";
        Directory.CreateDirectory(Presets);
        File.WriteAllText(Path.Combine(Presets, "UiTest_MyLibrary.json"), JsonSerializer.Serialize(
            new
            {
                name = "My Library",
                description = "Kodi metadata, posters and season folders named \"Season 1\".",
                mediaScoutVersion = "",
                settings = new Dictionary<string, object> { ["SeasonNameFormat"] = original, ["SaveXBMCMeta"] = false },
            },
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
        try
        {
            WithSettingsTab("Presets", "cboPresets", settings =>
            {
                SelectPreset(settings, "My Library");
                Press(settings, "Open");
                Answer("Yes");

                SelectTab(settings, "TV Shows", "txtSeasonNameFormat");
                EnterText(settings, "txtSeasonNameFormat", "Season {1}");
                SelectTab(settings, "Presets", "cboPresets");
                Wait(() => TextOf(ById(settings, "lblActivePreset")).Contains("(modified)", StringComparison.Ordinal), "the preset to read as modified");
                Shoot(settings, "settings-presets");

                Press(settings, "Save");
                Window confirm = App.FindWindowByTitle(MessageCaptions.Presets, TimeSpan.FromSeconds(5))
                    ?? throw new InvalidOperationException("Save did not ask");
                Shoot(confirm, "preset-save-confirm");
                Press(confirm, "No");
                Wait(() => App.FindWindowByTitle(MessageCaptions.Presets, TimeSpan.FromMilliseconds(300)) is null, "the question to close");

                SelectTab(settings, "Service Authentication", "chkShowAllKeys");
                Shoot(settings, "settings-service-authentication");
                SelectTab(settings, "Subtitles", "txtSubtitleLanguages");
                Shoot(settings, "settings-subtitles");

                // Put the season format back by opening the preset again, discarding the change.
                SelectTab(settings, "Presets", "cboPresets");
                SelectPreset(settings, "My Library");
                Press(settings, "Open");
                Answer("Yes");
            });

            FileMenu("Open...");
            Window open = Dialog(DialogNames.OpenPresetTitle);
            Shoot(open, "preset-open");
            Press(open, "Cancel");
            Wait(() => App.FindWindowByTitle(DialogNames.OpenPresetTitle, TimeSpan.FromMilliseconds(300)) is null, "the Open Preset dialog to close");
        }
        finally
        {
            File.Delete(Path.Combine(Presets, "UiTest_MyLibrary.json"));
        }
    }
}
