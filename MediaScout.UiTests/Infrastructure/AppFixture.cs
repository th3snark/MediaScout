using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Tools;
using FlaUI.UIA3;
using MediaScout.TestServices;

namespace MediaScout.UiTests;

/// <summary>
/// Starts the built MediaScout.exe once for a test class and hands out its main window. The app runs from a scratch COPY of
/// the build, with MEDIASCOUT_TEST_ROOT pointing at a scratch data root, so it never reads or writes the user's real settings,
/// logs, presets or cache, and its single-instance names differ from the real app's. The TV library it opens is a temp folder.
/// One thing still lands outside the scratch root: .NET keys user.config to the exe path, so the copy gets its own folder
/// under %LOCALAPPDATA%\E2e4, which this fixture deletes on dispose.
/// </summary>
public sealed class AppFixture : IDisposable
{
    public const string EnableVariable = "MEDIASCOUT_UI_TESTS";

    private readonly UIA3Automation? _automation;
    private readonly string _scratch;
    private string? _root;
    private readonly HashSet<string> _identityFoldersBefore;
    private readonly string[] _realDataBefore;

    public AppFixture()
    {
        _scratch = Path.Combine(Path.GetTempPath(), "MediaScoutUiTests_" + Guid.NewGuid().ToString("N"));
        _identityFoldersBefore = ListIdentityFolders();
        _realDataBefore = SnapshotRealData();

        if (SkipReason() is not null)
        {
            return;
        }

        LibraryFolder = Path.Combine(_scratch, "library", "TV");
        MovieFolder = Path.Combine(_scratch, "library", "Movies");
        string root = Path.Combine(_scratch, "root");
        string appCopy = Path.Combine(_scratch, "app");
        Directory.CreateDirectory(Path.Combine(root, "Settings"));
        TestLibrary.Create(LibraryFolder);
        TestLibrary.CreateMovies(MovieFolder);
        File.WriteAllText(Path.Combine(root, "Settings", "user.config"), TestLibrary.UserConfig(LibraryFolder, MovieFolder));
        _root = root;
        _appCopy = appCopy;
        WriteScript(new FakeMetadataScript());
        CopyDirectory(Path.GetDirectoryName(FindBuiltExe())!, appCopy);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "MediaScout.TestServices.dll"), Path.Combine(appCopy, "MediaScout.TestServices.dll"), overwrite: true);
        _automation = new UIA3Automation();

        try
        {
            Launch();
        }
        catch
        {
            // xUnit does not call Dispose when the constructor throws, so clean up the process, scratch copy and identity folder here.
            Dispose();
            throw;
        }
    }

    private readonly string? _appCopy;

    // Starts the scratch copy and waits for its maximised main window.
    private void Launch()
    {
        ProcessStartInfo start = new(Path.Combine(_appCopy!, "MediaScout.exe")) { WorkingDirectory = _appCopy, UseShellExecute = false, Arguments = "/Maximized" };
        start.Environment["MEDIASCOUT_TEST_ROOT"] = _root;
        start.Environment["MEDIASCOUT_TEST_SERVICES"] = Path.Combine(_appCopy!, "MediaScout.TestServices.dll"); // scripted metadata: nothing touches the network
        App = Application.Launch(start);

        Window main = Retry.WhileNull(
            () => App.GetAllTopLevelWindows(_automation!).FirstOrDefault(w => MediaScout.Helpers.DialogNames.IsMainTitle(w.Title)),
            TimeSpan.FromSeconds(60), TimeSpan.FromMilliseconds(500)).Result
            ?? throw new InvalidOperationException("The main window did not appear. Screenshot: " + Screenshot("main-window-missing"));
        MainWindow = main;

        // The default window is small: tiles in the Seasons / Episodes galleries sit below its bottom edge, out of reach of a
        // click. The /Maximized switch above starts the app maximised, so every panel has room and every test sees the same layout;
        // wait for it to settle (asking again if it somehow did not take).
        bool IsMaximised() => main.Patterns.Window.Pattern.WindowVisualState.ValueOrDefault == FlaUI.Core.Definitions.WindowVisualState.Maximized;
        if (!Retry.WhileFalse(IsMaximised, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(100)).Success)
        {
            main.Patterns.Window.Pattern.SetWindowVisualState(FlaUI.Core.Definitions.WindowVisualState.Maximized);
            Retry.WhileFalse(IsMaximised, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(100));
        }
    }

    /// <summary>
    /// The file each recovery is noted in (see <see cref="Restart"/>); <c>run-ui.ps1</c> prints it after a run, so a test that
    /// passed only after a restart still shows up.
    /// </summary>
    public static string RecoveryLog => Path.Combine(Path.GetTempPath(), "mediascout-ui-screenshots", "recoveries.log");

    /// <summary>
    /// Closes the shared app and starts it again (same scratch copy, settings and data root), after taking a screenshot of the state
    /// it was stuck in and noting why in <see cref="RecoveryLog"/>. Used when the app has died or a test left it unusable, so that one
    /// bad state fails one test instead of every test after it.
    /// </summary>
    public void Restart(string reason)
    {
        string shot = Screenshot($"recovery-{DateTime.Now:HHmmss}");
        File.AppendAllText(RecoveryLog, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} restarted the app: {reason}. Screenshot: {shot}{Environment.NewLine}");
        try
        {
            App?.Kill();
        }
        catch
        {
            // Already gone.
        }

        // Wait for the process to end, so its single-instance mutex is free for the new one.
        for (int i = 0; i < 50 && App is { HasExited: false }; i++)
        {
            Thread.Sleep(100);
        }

        Launch();
    }

    /// <summary>True when the app process has ended (a crash, or a test that closed it).</summary>
    public bool HasExited
    {
        get
        {
            try
            {
                return App is null || App.HasExited;
            }
            catch
            {
                return true;
            }
        }
    }

    /// <summary>Sets what the fake metadata services return from now on (they re-read it on every call).</summary>
    public void WriteScript(FakeMetadataScript script) =>
        File.WriteAllText(Path.Combine(_root!, "fake-metadata.json"), System.Text.Json.JsonSerializer.Serialize(script));

    /// <summary>Everything the app has logged so far (the transcript grid only shows a few rows), from the scratch Logs folder.</summary>
    public string LogText()
    {
        string logs = Path.Combine(_root!, "Logs");
        if (!Directory.Exists(logs))
        {
            return string.Empty;
        }

        return string.Join(Environment.NewLine, Directory.GetFiles(logs).OrderBy(f => f).Select(f =>
        {
            using FileStream stream = new(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using StreamReader reader = new(stream);
            return reader.ReadToEnd();
        }));
    }

    /// <summary>
    /// The value of a setting in the scratch root's canonical backup (Settings\user.config), which the app mirrors there when
    /// the Settings dialog closes; null when the file or the setting is absent.
    /// </summary>
    public string? SavedSetting(string name)
    {
        string path = Path.Combine(_root!, "Settings", "user.config");
        if (!File.Exists(path))
        {
            return null;
        }

        using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return System.Xml.Linq.XDocument.Load(stream).Descendants("setting")
            .FirstOrDefault(s => (string?)s.Attribute("name") == name)?.Element("value")?.Value;
    }

    /// <summary>The scratch data root the app was started with (its Settings, Logs and Presets folders live under it).</summary>
    public string DataRoot => _root!;

    public Application? App { get; private set; }

    public Window? MainWindow { get; private set; }

    public string? LibraryFolder { get; }

    public string? MovieFolder { get; }

    public AutomationBase Automation => _automation!;

    /// <summary>Why the UI tests cannot run on this machine right now, or null when they can.</summary>
    public static string? SkipReason()
    {
        if (Environment.GetEnvironmentVariable(EnableVariable) != "1")
        {
            return $"set {EnableVariable}=1 to run the UI tests (they drive the real app on the desktop)";
        }

        if (Process.GetProcessesByName("MediaScout").Length > 0)
        {
            return "MediaScout is running; close it first (the tests must not touch a real session)";
        }

        return null;
    }

    public string Screenshot(string name)
    {
        string dir = Path.Combine(Path.GetTempPath(), "mediascout-ui-screenshots");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, name + ".png");
        Capture.Screen().ToFile(path);
        return path;
    }

    /// <summary>
    /// Finds a window of the app by (part of) its title through raw Win32, then wraps it for UIA. UIA's own window list misses
    /// modal ShowDialog windows (and MessageBoxes) in this app, so every dialog is discovered this way.
    /// </summary>
    public Window? FindWindowByTitle(string titlePart, TimeSpan timeout)
    {
        // A short timeout means "is it open right now?": one pass, no sleeping (polling callers such as Wait() repeat it themselves).
        if (timeout < TimeSpan.FromMilliseconds(500))
        {
            return TryFindWindow(titlePart);
        }

        return Retry.WhileNull(() => TryFindWindow(titlePart), timeout, TimeSpan.FromMilliseconds(250)).Result;
    }

    private Window? TryFindWindow(string titlePart)
    {
        uint pid = (uint)App!.ProcessId;
        IntPtr mainHandle = MainWindow!.Properties.NativeWindowHandle.ValueOrDefault;
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows((hwnd, _) =>
            {
                GetWindowThreadProcessId(hwnd, out uint owner);
                if (owner == pid && hwnd != mainHandle && IsWindowVisible(hwnd))
                {
                    StringBuilder text = new(256);
                    GetWindowText(hwnd, text, text.Capacity);
                    if (text.ToString().Contains(titlePart, StringComparison.OrdinalIgnoreCase))
                    {
                        found = hwnd;
                        return false;
                    }
                }

                return true;
            }, IntPtr.Zero);
            return found == IntPtr.Zero ? null : _automation!.FromHandle(found).AsWindow();
        }
    }

    /// <summary>
    /// Dismisses any dialog or message box left open by an earlier test (everything except the main window), preferring a
    /// No / Cancel / OK button so nothing is confirmed, so one failed test cannot block the rest of the suite.
    /// </summary>
    public void CloseStrayWindows()
    {
        uint pid = (uint)App!.ProcessId;
        IntPtr mainHandle = MainWindow!.Properties.NativeWindowHandle.ValueOrDefault;
        for (int pass = 0; pass < 5; pass++)
        {
            List<IntPtr> strays = [];
            EnumWindows((hwnd, _) =>
            {
                GetWindowThreadProcessId(hwnd, out uint owner);
                if (owner == pid && hwnd != mainHandle && IsWindowVisible(hwnd))
                {
                    strays.Add(hwnd);
                }

                return true;
            }, IntPtr.Zero);
            if (strays.Count == 0)
            {
                return;
            }

            foreach (IntPtr hwnd in strays)
            {
                try
                {
                    Window window = _automation!.FromHandle(hwnd).AsWindow();
                    AutomationElement? button = new[] { "No", "Cancel", "OK" }
                        .Select(name => window.FindFirstDescendant(c => c.ByControlType(FlaUI.Core.Definitions.ControlType.Button).And(c.ByName(name))))
                        .FirstOrDefault(b => b is not null);
                    if (button is not null)
                    {
                        button.AsButton().Invoke();
                    }
                    else
                    {
                        window.Close();
                    }
                }
                catch
                {
                    // Went away while we looked.
                }
            }

            Thread.Sleep(400);
        }
    }

    /// <summary>
    /// Files that changed in the user's real data folders since the fixture started (empty when nothing outside the scratch
    /// root was touched). New identity folders under %LOCALAPPDATA%\E2e4 are expected for the copy and are not reported here.
    /// </summary>
    public string[] RealDataChanges() =>
        [.. SnapshotRealData().Except(_realDataBefore).Concat(_realDataBefore.Except(SnapshotRealData()))];

    public void Dispose()
    {
        if (App is not null)
        {
            try
            {
                App.Close();
                if (!App.HasExited)
                {
                    App.Kill();
                }
            }
            catch
            {
                // Already gone.
            }
        }

        _automation?.Dispose();

        // The copy's own user.config identity folder(s) - only ones that did not exist when we started.
        foreach (string folder in ListIdentityFolders().Except(_identityFoldersBefore))
        {
            TryDelete(folder);
        }

        TryDelete(_scratch);
    }

    internal static void TryDelete(string path)
    {
        for (int attempt = 0; attempt < 10 && Directory.Exists(path); attempt++)
        {
            try
            {
                Directory.Delete(path, recursive: true);
            }
            catch (IOException)
            {
                Thread.Sleep(300);
            }
            catch (UnauthorizedAccessException)
            {
                Thread.Sleep(300);
            }
        }
    }

    private static HashSet<string> ListIdentityFolders()
    {
        string e2e4 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "E2e4");
        return Directory.Exists(e2e4) ? [.. Directory.GetDirectories(e2e4)] : [];
    }

    // path|length|last-write for every file in the user's real MediaScout data folders. Identity folders created during the
    // run are excluded (they belong to the scratch copy); everything that existed before must be unchanged afterwards.
    private string[] SnapshotRealData()
    {
        string appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MediaScout");
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        List<string> files = [];

        void Add(string folder)
        {
            if (Directory.Exists(folder))
            {
                files.AddRange(Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                    .Select(f => { FileInfo i = new(f); return $"{f}|{i.Length}|{i.LastWriteTimeUtc.Ticks}"; }));
            }
        }

        Add(appData);
        Add(Path.Combine(local, "MediaScout"));
        foreach (string identity in ListIdentityFolders().Where(_identityFoldersBefore.Contains))
        {
            Add(identity);
        }

        return [.. files];
    }

    internal static string FindBuiltExe()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MediaScout.slnx")))
        {
            dir = dir.Parent;
        }

        string bin = Path.Combine(dir?.FullName ?? throw new InvalidOperationException("MediaScout.slnx not found above " + AppContext.BaseDirectory), "MediaScout", "bin");
        return Directory.GetFiles(bin, "MediaScout.exe", SearchOption.AllDirectories)
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault() ?? throw new FileNotFoundException("MediaScout.exe has not been built");
    }

    internal static void CopyDirectory(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (string file in Directory.GetFiles(source))
        {
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)), overwrite: true);
        }

        foreach (string sub in Directory.GetDirectories(source))
        {
            CopyDirectory(sub, Path.Combine(target, Path.GetFileName(sub)));
        }
    }

    internal delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")]
    internal static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll")]
    internal static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    [DllImport("user32.dll")]
    internal static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    internal static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int maxCount);
}
