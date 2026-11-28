using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MediaScout.Tests.Support;

/// <summary>
/// Reports XAML binding errors raised while a real window is up, and walks its visual tree. Also gives the test
/// thread an <see cref="Application"/> carrying the app's theme dictionaries, so tests avoid the real startup
/// (which touches user settings).
/// </summary>
internal sealed class WindowHost : IDisposable
{
    private sealed class BindingErrorListener : TraceListener
    {
        public List<string> Errors { get; } = [];

        public override void Write(string? message) => Errors.Add(message ?? "");

        public override void WriteLine(string? message) => Errors.Add(message ?? "");
    }

    private readonly BindingErrorListener _listener = new();

    public WindowHost()
    {
        EnsureApplication();
        PresentationTraceSources.Refresh();
        PresentationTraceSources.DataBindingSource.Listeners.Add(_listener);
        PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Error;
    }

    public IReadOnlyList<string> BindingErrors => _listener.Errors;

    private static void EnsureApplication()
    {
        // Static resources in the panels resolve while they are constructed, so the theme must be on the Application.
        // Only one Application can ever exist per process and it is bound to the thread that made it, so every test
        // that uses a host must run on that one UI thread (keep them in one test class).
        if (Application.Current is not null)
        {
            return;
        }

        Application app = new() { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add(new Wpf.Ui.Markup.ThemesDictionary { Theme = Wpf.Ui.Appearance.ApplicationTheme.Dark });
        app.Resources.MergedDictionaries.Add(new Wpf.Ui.Markup.ControlsDictionary());
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/MediaScout;component/Themes/AppTheme.xaml") });
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/MediaScout;component/Themes/AvalonDockTheme.xaml") });
    }

    /// <summary>Shows <paramref name="window"/>, lets bindings and layout run, and returns the binding errors raised meanwhile.</summary>
    public async Task<IReadOnlyList<string>> ShowAndSettleAsync(Window window)
    {
        window.Show();
        await Settle(window);
        return BindingErrors;
    }

    /// <summary>
    /// When the MEDIASCOUT_UI_SHOTS environment variable names a folder, renders <paramref name="window"/> to
    /// "&lt;name&gt;.png" there (and does nothing otherwise, so normal runs write no files). Lets a developer - or
    /// Claude, reading the PNG - look at the real XAML with the app's theme without launching the app or touching
    /// user settings. Call it after the window has settled.
    /// </summary>
    public static void CaptureIfRequested(Window window, string name)
    {
        string? folder = Environment.GetEnvironmentVariable("MEDIASCOUT_UI_SHOTS");
        if (string.IsNullOrWhiteSpace(folder))
        {
            return;
        }

        Directory.CreateDirectory(folder);
        window.UpdateLayout();
        int width = Math.Max(1, (int)Math.Ceiling(window.ActualWidth));
        int height = Math.Max(1, (int)Math.Ceiling(window.ActualHeight));
        RenderTargetBitmap bitmap = new(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(window);

        PngBitmapEncoder encoder = new();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        string safe = string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        using FileStream stream = File.Create(Path.Combine(folder, safe + ".png"));
        encoder.Save(stream);
    }

    public static Task Settle(Window window) =>
        window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ContextIdle).Task;

    public static List<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        List<T> found = [];
        Collect(root, found);
        return found;
    }

    private static void Collect<T>(DependencyObject node, List<T> found) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(node, i);
            if (child is T match)
            {
                found.Add(match);
            }

            Collect(child, found);
        }
    }

    public void Dispose()
    {
        PresentationTraceSources.DataBindingSource.Listeners.Remove(_listener);
    }
}
