using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MediaScout.Helpers;

namespace MediaScout.Controls
{
    public partial class ImageUserControl : UserControl
    {
        public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
            nameof(Source), typeof(ImageSource), typeof(ImageUserControl),
            new PropertyMetadata(null, OnSourceChanged));

        public static readonly DependencyProperty ShowFrameProperty = DependencyProperty.Register(
            nameof(ShowFrame), typeof(bool), typeof(ImageUserControl),
            new PropertyMetadata(true, OnShowFrameChanged));

        public static readonly DependencyProperty PlaceholderSourceProperty = DependencyProperty.Register(
            nameof(PlaceholderSource), typeof(ImageSource), typeof(ImageUserControl),
            new PropertyMetadata(null, OnPlaceholderSourceChanged));

        /// <summary>
        /// A local file path or an http(s) URL. When set, this control loads the image itself -
        /// asynchronously, off the UI thread, through <see cref="ImageLoader"/> - and drives
        /// <see cref="Source"/>/<see cref="SetLoading"/>/the placeholder panel accordingly.
        /// SourcePath and Source are two different ways to feed this control; a binding should use
        /// exactly one of them, never both (see <see cref="OnSourceChanged"/>).
        /// </summary>
        public static readonly DependencyProperty SourcePathProperty = DependencyProperty.Register(
            nameof(SourcePath), typeof(string), typeof(ImageUserControl),
            new PropertyMetadata(null, OnSourcePathChanged));

        /// <summary>
        /// Target <c>DecodePixelWidth</c> for a SourcePath load; 0 means full resolution. Fixed
        /// per call site (actor thumb, gallery tile, detail pane, ...) rather than derived from
        /// layout - several hosting templates apply a zoom ScaleTransform, and deriving from
        /// ActualWidth would re-decode on every zoom change and starve the cache of a stable key.
        /// </summary>
        public static readonly DependencyProperty DecodeWidthProperty = DependencyProperty.Register(
            nameof(DecodeWidth), typeof(int), typeof(ImageUserControl),
            new PropertyMetadata(0));

        /// <summary>
        /// Decode width used for the hover enlargement when it's loaded at a smaller
        /// <see cref="DecodeWidth"/> than this - see <see cref="BorderImage_ToolTipOpening"/>.
        /// </summary>
        public static readonly DependencyProperty PreviewDecodeWidthProperty = DependencyProperty.Register(
            nameof(PreviewDecodeWidth), typeof(int), typeof(ImageUserControl),
            new PropertyMetadata(800));

        /// <summary>
        /// Lets a gallery of many tiles opt out of showing an indeterminate ProgressBar per tile
        /// while its SourcePath loads.
        /// </summary>
        public static readonly DependencyProperty ShowLoadingIndicatorProperty = DependencyProperty.Register(
            nameof(ShowLoadingIndicator), typeof(bool), typeof(ImageUserControl),
            new PropertyMetadata(true));

        // SourcePath load state. _loadGeneration is bumped on every BeginLoad/Unloaded; a
        // completion whose captured generation no longer matches belongs to a superseded load and
        // must not touch the control - a CancellationTokenSource alone isn't enough, since a decode
        // that finished a moment before Cancel() resumes still holding a perfectly valid result for
        // the OLD path.
        private CancellationTokenSource? _sourcePathCts;
        private int _loadGeneration;
        private string? _loadedPath;
        private string? _previewPath;
        private bool _isApplyingLoadResult;
        private bool _hasAttemptedLoad;

        // Kept alive in this field (rather than only passed inline) specifically so
        // ImageLoader's weak subscriber list doesn't collect it out from under us while this
        // control is still alive - see ImageLoader.AddWeakFileChangedHandler.
        private readonly EventHandler<ImageFileChangedEventArgs> _fileChangedHandler;

        public ImageUserControl()
        {
            InitializeComponent();
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;

            _fileChangedHandler = OnImageFileChanged;
            ImageLoader.AddWeakFileChangedHandler(_fileChangedHandler);
        }

        /// <summary>Shows or hides the loading bar.</summary>
        public bool SetLoading
        {
            get;
            set
            {
                field = value;
                prgLoading.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        public ImageSource? Source
        {
            get { return (ImageSource?)GetValue(SourceProperty); }
            set { SetValue(SourceProperty, value); }
        }

        /// <summary>
        /// When false, suppresses the control's own bevelled border/drop-shadow chrome (used by
        /// callers that already provide their own framing, so the swap-in doesn't double it up).
        /// </summary>
        public bool ShowFrame
        {
            get { return (bool)GetValue(ShowFrameProperty); }
            set { SetValue(ShowFrameProperty, value); }
        }

        /// <summary>
        /// A "no photo"/"no image" fallback image, if any, that Source may be set to (typically via
        /// a binding's TargetNullValue) when there's no real image to show. When Source is currently
        /// equal to this, the enlargement tooltip is suppressed. See <see cref="UpdateTooltipEnabled"/>.
        /// </summary>
        public ImageSource? PlaceholderSource
        {
            get { return (ImageSource?)GetValue(PlaceholderSourceProperty); }
            set { SetValue(PlaceholderSourceProperty, value); }
        }

        public string? SourcePath
        {
            get { return (string?)GetValue(SourcePathProperty); }
            set { SetValue(SourcePathProperty, value); }
        }

        public int DecodeWidth
        {
            get { return (int)GetValue(DecodeWidthProperty); }
            set { SetValue(DecodeWidthProperty, value); }
        }

        public int PreviewDecodeWidth
        {
            get { return (int)GetValue(PreviewDecodeWidthProperty); }
            set { SetValue(PreviewDecodeWidthProperty, value); }
        }

        public bool ShowLoadingIndicator
        {
            get { return (bool)GetValue(ShowLoadingIndicatorProperty); }
            set { SetValue(ShowLoadingIndicatorProperty, value); }
        }

        private static void OnSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (ImageUserControl)d;

            // Catches a template/binding mistake, not a runtime condition: SourcePath already owns
            // Source once it's set, so a direct Source binding alongside it would fight the loader.
            // Compiled out in Release builds.
            Debug.Assert(
                control._isApplyingLoadResult || string.IsNullOrEmpty(control.SourcePath),
                "ImageUserControl.Source was set directly while SourcePath is also set - bind only one of them.");

            var value = (ImageSource?)e.NewValue;
            control.imgImage.Source = value;
            control.imgPreview.Source = value;
            control.SetLoading = false;
            control.UpdateTooltipEnabled();
        }

        private static void OnShowFrameChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (ImageUserControl)d;
            control.borderImage.Style = (bool)e.NewValue
                ? (Style)control.FindResource("AppBevelledImageBorderStyle")
                : (Style)control.FindResource("AppFramelessImageBorderStyle");
        }

        private static void OnPlaceholderSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((ImageUserControl)d).UpdateTooltipEnabled();
        }

        private static void OnSourcePathChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((ImageUserControl)d).BeginLoad();
        }

        /// <summary>
        /// The control isn't necessarily in the visual tree yet when its DataTemplate first
        /// assigns SourcePath (a binding can resolve before Loaded fires), so a load kicked off
        /// here has nothing to attach to. OnLoaded picks up anything that was set before this
        /// point, and BeginLoad no-ops early via the !IsLoaded check when it isn't.
        ///
        /// _hasAttemptedLoad (rather than comparing _loadedPath to SourcePath) is what makes a
        /// never-resolved SourcePath work correctly: a binding whose value is null from the start
        /// (e.g. an actor with no thumb on disk) sets the DP to null, which never differs from its
        /// own default, so the DP's PropertyChangedCallback never fires and BeginLoad is never
        /// triggered that way. Without this flag, _loadedPath (null) would equal SourcePath (null)
        /// here too, and the control would sit permanently blank instead of showing PlaceholderSource
        /// - exactly the case the old Source+TargetNullValue binding always handled correctly, since
        /// TargetNullValue substitutes the placeholder inside the Binding itself before SetValue ever
        /// sees a null.
        /// </summary>
        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (!_hasAttemptedLoad || !string.Equals(_loadedPath, SourcePath, StringComparison.OrdinalIgnoreCase))
            {
                BeginLoad();
            }
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            _sourcePathCts?.Cancel();
            _sourcePathCts?.Dispose();
            _sourcePathCts = null;

            // Orphans anything still in flight so a late completion can never write into a
            // container WPF has already unloaded (and may reuse for a different data item).
            _loadGeneration++;
        }

        /// <summary>
        /// Cache freshness alone (ImageLoader keys on last-write-time) isn't enough to make an open
        /// panel light up mid-scan: when a download overwrites the SAME path this control is already
        /// showing, SourcePath's bound value is textually unchanged, so WPF's DP system never raises
        /// a change notification and BeginLoad never re-fires on its own. This handler is how a
        /// completed download reaches a control that's already displaying that exact path.
        /// May arrive on whatever thread published the message (a scout's background thread), so it
        /// marshals to the UI thread before touching anything.
        /// </summary>
        private void OnImageFileChanged(object? sender, ImageFileChangedEventArgs e)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => OnImageFileChanged(sender, e)));
                return;
            }

            if (!string.IsNullOrEmpty(SourcePath) && string.Equals(SourcePath, e.FilePath, StringComparison.OrdinalIgnoreCase))
            {
                Reload();
            }
        }

        /// <summary>
        /// Forces a re-resolve of the current SourcePath even though its value hasn't changed - the
        /// public escape hatch for the same "same path, new bytes" case OnImageFileChanged handles
        /// automatically. Cheap when nothing on disk actually changed, since ImageLoader's cache
        /// keys on last-write-time and returns a fast hit in that case.
        /// </summary>
        public void Reload()
        {
            if (!string.IsNullOrWhiteSpace(SourcePath))
            {
                BeginLoad();
            }
        }

        private void BeginLoad()
        {
            _hasAttemptedLoad = true;

            _sourcePathCts?.Cancel();
            _sourcePathCts?.Dispose();
            _sourcePathCts = null;

            int generation = ++_loadGeneration;
            string? path = SourcePath;

            if (string.IsNullOrWhiteSpace(path))
            {
                _loadedPath = null;
                _previewPath = null;
                ApplyLoadedImage(null);
                return;
            }

            if (!IsLoaded)
            {
                return;
            }

            _sourcePathCts = new CancellationTokenSource();
            _ = RunLoadAsync(path, DecodeWidth, generation, _sourcePathCts.Token);
        }

        private async Task RunLoadAsync(string path, int decodeWidth, int generation, CancellationToken cancellationToken)
        {
            try
            {
                Task<BitmapImage?> loadTask = ImageLoader.LoadAsync(path, decodeWidth, cancellationToken);

                // Only surface the spinner if the wait will actually be perceptible - a cache hit
                // or a small decode completes in single-digit milliseconds, and flashing a spinner
                // on and off across dozens of tiles for that long reads as a flicker storm.
                if (ShowLoadingIndicator
                    && await Task.WhenAny(loadTask, Task.Delay(150, cancellationToken)).ConfigureAwait(true) != loadTask
                    && generation == _loadGeneration)
                {
                    ApplyLoadedImage(null); // shows PlaceholderSource (or the "no image" panel)
                    SetLoading = true; // must follow ApplyLoadedImage - it drives Source, whose
                                       // change callback unconditionally resets SetLoading to false
                }

                BitmapImage? image = await loadTask.ConfigureAwait(true);

                if (generation != _loadGeneration)
                {
                    return; // superseded by a newer path/unload; drop the result on the floor
                }

                SetLoading = false;
                _loadedPath = image != null ? path : null;
                _previewPath = null;
                ApplyLoadedImage(image);
            }
            catch (OperationCanceledException)
            {
                // Expected on path change or unload.
            }
            catch (Exception)
            {
                // Deliberate swallow: TaskScheduler.UnobservedTaskException already logs, and one
                // unreadable/corrupt image must degrade to a placeholder, not surface as a crash.
                if (generation == _loadGeneration)
                {
                    SetLoading = false;
                    _loadedPath = null;
                    ApplyLoadedImage(null);
                }
            }
        }

        // Shared by both the real result (image != null) and every "nothing to show" case
        // (no path, load failed, load still pending): falls back to PlaceholderSource when one is
        // configured, otherwise the "No Image" glyph panel - the same fallback order the app's
        // existing TargetNullValue bindings already rely on.
        private void ApplyLoadedImage(BitmapImage? image)
        {
            _isApplyingLoadResult = true;
            try
            {
                if (image != null)
                {
                    Source = image;
                    spPlaceholder.Visibility = Visibility.Collapsed;
                }
                else if (PlaceholderSource != null)
                {
                    Source = PlaceholderSource;
                    spPlaceholder.Visibility = Visibility.Collapsed;
                }
                else
                {
                    Source = null;
                    spPlaceholder.Visibility = Visibility.Visible;
                }
            }
            finally
            {
                _isApplyingLoadResult = false;
            }
        }

        /// <summary>
        /// Lazily loads a larger decode of the already-displayed SourcePath the first time the
        /// hover enlargement opens, so a thumbnail decoded small (an actor headshot at 128px, say)
        /// doesn't enlarge blurry. No-ops for the classic Source-binding path (nothing was ever
        /// downscaled) and once DecodeWidth already meets PreviewDecodeWidth.
        /// </summary>
        private async void BorderImage_ToolTipOpening(object sender, ToolTipEventArgs e)
        {
            if (DecodeWidth <= 0
                || DecodeWidth >= PreviewDecodeWidth
                || string.IsNullOrEmpty(_loadedPath)
                || string.Equals(_previewPath, _loadedPath, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            string path = _loadedPath;
            BitmapImage? preview = await ImageLoader.LoadAsync(path, PreviewDecodeWidth, CancellationToken.None).ConfigureAwait(true);

            if (preview != null && string.Equals(_loadedPath, path, StringComparison.OrdinalIgnoreCase))
            {
                imgPreview.Source = preview;
                _previewPath = path;
            }
        }

        /// <summary>
        /// The tooltip is normally enabled whenever a real Source is showing, but callers that fall
        /// back to a static "no photo"/"no image" resource via TargetNullValue (e.g. MainWindow's
        /// actor/crew silhouette) can set PlaceholderSource to that same resource so the enlargement
        /// tooltip doesn't fire for the placeholder itself - only for a genuine downloaded image.
        /// </summary>
        private void UpdateTooltipEnabled()
        {
            var isRealImage = Source != null && !ReferenceEquals(Source, PlaceholderSource);
            ToolTipService.SetIsEnabled(borderImage, isRealImage);
        }

        public string? Filename { get; set; }

        public string PlaceholderText
        {
            get { return txtPlaceholder.Text; }
            set { txtPlaceholder.Text = value; }
        }

        /// <summary>How the picture fills the control.</summary>
        public Stretch Stretch
        {
            get;
            set
            {
                field = value;
                imgImage.Stretch = value;
            }
        } = Stretch.Fill;
    }
}
