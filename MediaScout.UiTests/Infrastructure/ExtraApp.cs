using System.Diagnostics;
using System.Text;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Tools;
using FlaUI.UIA3;

namespace MediaScout.UiTests;

/// <summary>
/// A second scratch copy of the app, started by a test that needs settings the shared app was not started with (the first-run
/// wizard, the start tab). It has its own scratch data root, libraries and single-instance names, so it runs beside the shared
/// app and never touches the real settings; the test disposes it when done.
/// </summary>
public sealed class ExtraApp : IDisposable
{
    private readonly string _scratch;
    private readonly UIA3Automation _automation = new();
    private readonly Application _app;
    private int? _followedProcessId;

    private ExtraApp(string scratch, string root, Application app)
    {
        _scratch = scratch;
        DataRoot = root;
        _app = app;
    }

    public string DataRoot { get; }

    public bool HasExited => _app.HasExited;

    /// <summary>
    /// For a copy that restarts itself (the wizard's Finish with a key entered): waits for the launched process to end, then for a new
    /// MediaScout.exe from this scratch copy, and from then on <see cref="FindWindow"/> looks at that one. False when none appeared.
    /// </summary>
    public bool FollowRestart(TimeSpan timeout)
    {
        string appDir = Path.Combine(_scratch, "app") + Path.DirectorySeparatorChar;
        System.Diagnostics.Process? Restarted() => System.Diagnostics.Process.GetProcessesByName("MediaScout")
            .FirstOrDefault(p => p.Id != _app.ProcessId && SafePath(p)?.StartsWith(appDir, StringComparison.OrdinalIgnoreCase) == true);

        System.Diagnostics.Process? next = Retry.WhileNull(Restarted, timeout, TimeSpan.FromMilliseconds(250)).Result;
        if (next is null)
        {
            return false;
        }

        _followedProcessId = next.Id;
        return true;
    }

    private static string? SafePath(System.Diagnostics.Process process)
    {
        try
        {
            return process.MainModule?.FileName;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Starts a copy whose scratch user.config takes the given FirstRun / StartTab / StartMaximised values, optionally with command-line
    /// arguments such as <c>/Maximized</c>; returns once the process is running.
    /// </summary>
    public static ExtraApp Launch(IReadOnlyDictionary<string, string> settings, string arguments = "")
    {
        string scratch = Path.Combine(Path.GetTempPath(), "MediaScoutUiTests_" + Guid.NewGuid().ToString("N"));
        string tv = Path.Combine(scratch, "library", "TV");
        string movies = Path.Combine(scratch, "library", "Movies");
        string root = Path.Combine(scratch, "root");
        string appCopy = Path.Combine(scratch, "app");
        Directory.CreateDirectory(Path.Combine(root, "Settings"));
        TestLibrary.Create(tv);
        TestLibrary.CreateMovies(movies);
        File.WriteAllText(Path.Combine(root, "Settings", "user.config"), TestLibrary.UserConfig(tv, movies, settings));
        File.WriteAllText(Path.Combine(root, "fake-metadata.json"), System.Text.Json.JsonSerializer.Serialize(new MediaScout.TestServices.FakeMetadataScript()));
        AppFixture.CopyDirectory(Path.GetDirectoryName(AppFixture.FindBuiltExe())!, appCopy);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "MediaScout.TestServices.dll"), Path.Combine(appCopy, "MediaScout.TestServices.dll"), overwrite: true);

        ProcessStartInfo start = new(Path.Combine(appCopy, "MediaScout.exe")) { WorkingDirectory = appCopy, UseShellExecute = false, Arguments = arguments };
        start.Environment["MEDIASCOUT_TEST_ROOT"] = root;
        start.Environment["MEDIASCOUT_TEST_SERVICES"] = Path.Combine(appCopy, "MediaScout.TestServices.dll");
        return new ExtraApp(scratch, root, Application.Launch(start));
    }

    /// <summary>Finds a visible window of this copy whose title is (or, when not exact, contains) the text. One pass when the timeout is short.</summary>
    public Window? FindWindow(string title, TimeSpan timeout, bool exact = false)
    {
        Window? TryFind()
        {
            uint pid = (uint)(_followedProcessId ?? _app.ProcessId);
            IntPtr found = IntPtr.Zero;
            AppFixture.EnumWindows((hwnd, _) =>
            {
                AppFixture.GetWindowThreadProcessId(hwnd, out uint owner);
                if (owner == pid && AppFixture.IsWindowVisible(hwnd))
                {
                    StringBuilder text = new(256);
                    AppFixture.GetWindowText(hwnd, text, text.Capacity);
                    string actual = text.ToString();
                    if (exact ? (title == MediaScout.Helpers.DialogNames.MainTitle ? MediaScout.Helpers.DialogNames.IsMainTitle(actual) : actual == title) : actual.Contains(title, StringComparison.OrdinalIgnoreCase))
                    {
                        found = hwnd;
                        return false;
                    }
                }

                return true;
            }, IntPtr.Zero);
            return found == IntPtr.Zero ? null : _automation.FromHandle(found).AsWindow();
        }

        return timeout < TimeSpan.FromMilliseconds(500)
            ? TryFind()
            : Retry.WhileNull(TryFind, timeout, TimeSpan.FromMilliseconds(250)).Result;
    }

    /// <summary>The value of a setting in this copy's saved settings file; null when the file or the setting is absent.</summary>
    public string? SavedSetting(string name)
    {
        string path = Path.Combine(DataRoot, "Settings", "user.config");
        if (!File.Exists(path))
        {
            return null;
        }

        using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return System.Xml.Linq.XDocument.Load(stream).Descendants("setting")
            .FirstOrDefault(s => (string?)s.Attribute("name") == name)?.Element("value")?.Value;
    }

    public void Dispose()
    {
        try
        {
            _app.Close();
            if (!_app.HasExited)
            {
                _app.Kill();
            }
        }
        catch
        {
            // Already gone.
        }

        if (_followedProcessId is int followed)
        {
            try
            {
                System.Diagnostics.Process.GetProcessById(followed).Kill();
            }
            catch
            {
                // Already gone.
            }
        }

        _automation.Dispose();
        AppFixture.TryDelete(_scratch);
    }
}
