using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using AvalonDock;
using AvalonDock.Layout;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Controls;
using MediaScout.Enums;
using MediaScout.Factories;
using MediaScout.GUITypes;
using MediaScout.Helpers;
using MediaScout.Messages;
using MediaScout.Services;
using MediaScout.ViewModels;
using Microsoft.Extensions.Logging;

namespace MediaScout
{
    /// <summary>
    /// Interaction logic for Window1.xaml
    /// </summary>
    public partial class MainWindow : Window, ViewModels.Settings.ISettingsHost
    {
        private readonly MainWindowDialogFactories _dialogFactories = null!;
        private readonly ILogger<MainWindow> _logger;
        private readonly TranscriptViewModel _transcriptViewModel;
        private readonly MovieListViewModel _movieListViewModel;
        private readonly TVShowListViewModel _tvShowListViewModel;
        private readonly StatusBarViewModel _statusBarViewModel;
        private readonly OperationBarViewModel _operationBar;
        private readonly IOperationsEngine _operationsEngine;
        private List<UIElement> _operationGatedControls = null!;
        private readonly IMessenger _messenger;
        // Forwarding properties over the list ViewModels, which now own these collections (and the
        // DispatchingCollection wrappers their DataContext bindings need) - kept as the same names
        // so the existing call sites throughout the not-yet-migrated FSWatcher/Fetch/Strip/Process
        // regions didn't need to change. See the plan history for the ownership-move rationale.
        private ObservableCollection<TVShow> _tvShowObservableCollection => _tvShowListViewModel.TVShows;
        private ObservableCollection<Movie> _movieObservableCollection => _movieListViewModel.Movies;

        private List<string> _allowedFileTypes = null!;

        private MediaScoutApp _mediaScoutApp = null!;
        private bool _windowRendered;

        private readonly DropBoxMonitor _dropBoxMonitor;

        private bool _resetTVfolder;
        private bool _resetMoviefolder;

        // The selected show, season, episode, movie and file live in the two list view models; only the actor row last
        // right-clicked is kept here.
        private Person? _selectedPerson;

        private string _cacheDirectory = null!;

        internal string CacheDirectory => _cacheDirectory;

        string ViewModels.Settings.ISettingsHost.CacheDirectory => CacheDirectory;

        void ViewModels.Settings.ISettingsHost.ApplyAppFontSizeFromSettings(double fontSize) => ApplyAppFontSizeFromSettings(fontSize);

        void ViewModels.Settings.ISettingsHost.ApplyTranscriptDockModeFromSettings(TranscriptDockMode mode) => ApplyTranscriptDockModeFromSettings(mode);

        void ViewModels.Settings.ISettingsHost.ApplyDisplaySettingsFromSettings() => ApplyDisplaySettingsFromSettings();

        void ViewModels.Settings.ISettingsHost.InitializeBusinessStateFromSettings() => InitializeBusinessStateFromSettings();

        void ViewModels.Settings.ISettingsHost.EmptyCache() => EmptyCache();

        void ViewModels.Settings.ISettingsHost.OpenCacheFolder() => OpenCacheFolder();

        private int _selectedTabIndex;



        public MediaScoutMessage.Message Message = null!;


        #region Window Routines

        public MainWindow(int SelectedTabIndex, MediaScoutApp mediaScoutApp, MainWindowDialogFactories dialogFactories, ILogger<MainWindow> logger, TranscriptViewModel transcriptViewModel, MovieListViewModel movieListViewModel, TVShowListViewModel tvShowListViewModel, StatusBarViewModel statusBarViewModel, IOperationsEngine operationsEngine, OperationBarViewModel operationBar, IMessenger messenger, IMetadataSearchService metadataSearchService, IImagePickerService imagePickerService)
        {
            _logger = logger;
            _transcriptViewModel = transcriptViewModel;
            _movieListViewModel = movieListViewModel;
            _tvShowListViewModel = tvShowListViewModel;
            _dropBoxMonitor = new DropBoxMonitor(
                Dispatcher,
                new DropBox(),
                () => _allowedFileTypes,
                _tvShowListViewModel.StartTVShowProcessAsync,
                _movieListViewModel.StartMovieProcessAsync,
                () => Message);
            _statusBarViewModel = statusBarViewModel;
            _operationsEngine = operationsEngine;
            _operationBar = operationBar;
            _messenger = messenger;

            Directory.CreateDirectory(_cacheDirectory = UserDataLocations.CacheFolder);

            try
            {
                InitializeComponent();
                SetUpTaskbarButtons();
                WireUpPanels();

                mnuHelp.DataContext = new HelpMenuViewModel(new HelpDialogs(this, () => dialogFactories.MetadataServicesDialogFactory.Create()), WebLinkHelper.OpenUrl);

                transcriptPanel.DataContext = _transcriptViewModel;
                movieListPanel.ViewModel = _movieListViewModel;
                tvShowListPanel.ViewModel = _tvShowListViewModel;
                statusBar.DataContext = _statusBarViewModel;

                (_mediaScoutApp, _selectedTabIndex, _dialogFactories) = (mediaScoutApp, SelectedTabIndex, dialogFactories);
                Message = new(TVScout_Message);

                _operationsEngine.OperationCompleted += OnOperationCompleted;

                // The cancel bar and taskbar only reflect the operation bar the engine writes to.
                mnuCancelBar.DataContext = _operationBar;
                _operationBar.PropertyChanged += (s, e) => ApplyOperationBar(e.PropertyName);




                // Settings live-apply: SettingsDialog publishes these instead of calling back into
                // MainWindow directly, so it doesn't need a full MainWindow reference for anything
                // beyond the handful of direct calls (cache management, full Reset re-init) that
                // aren't really "a setting changed" notifications. See the Settings live-apply
                // phase plan history.
                _messenger.Register<MainWindow, AllowedFileTypesChangedMessage>(this, (r, m) => r.RefreshAllowedFileTypes());
                _messenger.Register<MainWindow, TVFoldersChangedMessage>(this, (r, m) => r.MarkTVFoldersChanged());
                _messenger.Register<MainWindow, MovieFoldersChangedMessage>(this, (r, m) => r.MarkMovieFoldersChanged());
                _messenger.Register<MainWindow, TVFSWatcherEnabledChangedMessage>(this, (r, m) => r.SetTVFSWatcherEnabled(m.Enabled));
                _messenger.Register<MainWindow, MovieFSWatcherEnabledChangedMessage>(this, (r, m) => r.SetMovieFSWatcherEnabled(m.Enabled));
                _messenger.Register<MainWindow, TVDropBoxPathChangedMessage>(this, (r, m) => r.OnTVDropBoxPathChanged(m.NewPath));
                _messenger.Register<MainWindow, MovieDropBoxPathChangedMessage>(this, (r, m) => r.OnMovieDropBoxPathChanged(m.NewPath));

                // Strip migration: TVShowListViewModel/MovieListViewModel's Strip commands publish
                // these instead of calling MainWindow's transcript/event-raising methods directly.
                // Each handler simply replays the exact call Strip made before this move - see the
                // Strip migration phase plan history.
                _messenger.Register<MainWindow, TranscriptLineMessage>(this, (r, m) => r.Message(m.Text, m.Type, m.Context));
                _messenger.Register<MainWindow, ActivateTranscriptPanelMessage>(this, (r, m) => r.ActivateTranscriptPanel());
                _messenger.Register<MainWindow, TVShowChangedMessage>(this, (r, m) => r.RebuildTVShow(m.TVShow, m.IsRemoved));
                _messenger.Register<MainWindow, SeasonChangedMessage>(this, (r, m) => r.RebuildSeason(m.Season, m.IsRemoved));
                _messenger.Register<MainWindow, EpisodeChangedMessage>(this, (r, m) => r.RebuildEpisode(m.Episode, m.IsRemoved));
                _messenger.Register<MainWindow, MovieChangedMessage>(this, (r, m) => r.RebuildMovie(m.Movie, m.IsRemoved));
                _messenger.Register<MainWindow, MovieFileChangedMessage>(this, (r, m) => r.RebuildMovieFile(m.MovieFile, m.IsRemoved));
                _messenger.Register<MainWindow, ActorThumbChangedMessage>(this, (r, m) => r.RefreshActorThumb(m.Person));

                // Phase 10 (Images) migration: TVShowListViewModel/MovieListViewModel's Change/Remove
                // image commands and IImagePickerService publish these instead of calling the
                // Update*Poster/Backdrop/Banner WPF display methods directly - see the Phase 10 plan history.
                _messenger.Register<MainWindow, TVShowImageChangedMessage>(this, (r, m) => r.UpdateTVPoster(m.TVShow, m.PosterType));
                _messenger.Register<MainWindow, SeasonImageChangedMessage>(this, (r, m) => r.UpdateSeasonPoster(m.Season, m.PosterType));
                _messenger.Register<MainWindow, EpisodePosterImageChangedMessage>(this, (r, m) => r.UpdateEpisodePoster(m.Episode, m.FileName));
                _messenger.Register<MainWindow, MovieImageChangedMessage>(this, (r, m) => r.UpdateMoviePoster(m.Movie, m.PosterType));
                _messenger.Register<MainWindow, MovieFileImageChangedMessage>(this, (r, m) => r.UpdateMovieFilePoster(m.MovieFile, m.PosterType));

                // A manual "Change Subtitle..." download only ever targets the currently-selected item,
                // so there's no need to match the message's (subtitle) FilePath against anything -
                // just refresh whichever item is selected right now.
                _messenger.Register<MainWindow, SubtitleFileChangedMessage>(this, (r, m) => r.RefreshSelectedItemExternalSubtitles());

                // The metadata caches have a folder each.
                Directory.CreateDirectory(Path.Combine(_cacheDirectory, "TVCache"));
                Directory.CreateDirectory(Path.Combine(_cacheDirectory, "MovieCache"));

                SetCancelButtons();
            }
            catch (Exception ex)
            {
                AppMessageBox.Show(ex.Message, MessageCaptions.Error);
            }
        }

        // Shared by dgMovieFilesDetailsRowStyle/dgSeasonsDetailsRowStyle/dgEpisodesDetailsRowStyle
        // (MainWindow.xaml) - DataGridRow doesn't select itself on right-click the way the gallery
        // tiles' ListBoxItems do, but the shared ContextMenu's MenuItem.Click handlers all act on
        // whatever is currently selected in the view models (movie file, season or episode), not
        // the ContextMenu's own DataContext - so the row needs to become selected before the menu
        // opens, not just highlighted after.
        private void DataGridRow_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            DataGridRow row = (DataGridRow)sender;
            if (!row.IsSelected)
            {
                // Like Explorer: right-clicking a row that is not selected selects just that row. Merely ADDING it left the row that
                // was selected before as the one the menu acted on, so Process / Strip hit a different season, episode or file
                // than the one right-clicked. Right-clicking inside an existing multi-selection keeps it.
                (ItemsControl.ItemsControlFromItemContainer(row) as DataGrid)?.UnselectAll();
                row.IsSelected = true;
            }
        }

        /// <summary>
        /// Wires the Panels/*.xaml UserControls back to their original, unchanged event handlers
        /// and pushes in the DataTemplates/ContextMenus/ItemTemplates that still live in this
        /// window's own Window.Resources - see MovieListPanel.xaml's header comment for why this
        /// can't be done declaratively from inside the UserControls' own XAML.
        /// </summary>
        private void WireUpPanels()
        {
            // Movies panel: action-button row, search, master list.
            movieListPanel.ListPanel.ProcessAllButton.Click += ProcessAllMovies;
            movieListPanel.ListPanel.StripAllButton.Click += StripAllMovies;
            movieListPanel.ListPanel.FetchAllButton.Click += FetchAllMovies;
            movieListPanel.ListPanel.ReloadAllButton.Click += ReloadAllMovies;
            movieListPanel.ListPanel.SearchBox.Search += SearchMovie;
            movieListPanel.ListPanel.ItemsListView.SelectionChanged += MoviesSelectionChanged;
            movieListPanel.ListPanel.ItemsListView.ItemTemplate = FindResource("MoviesTemplate") as DataTemplate;
            movieListPanel.KeyDown += MoviesKeyPressed;

            // Movies panel: movie detail view. SaveButton is bound to ViewModel.SaveMovieCommand
            // in MovieDetailPanel.xaml instead of wired here - see MovieListPanel's ViewModel DP.
            movieListPanel.MovieDetailPanel.MovieBackdropImage.ContextMenu = FindResource("MovieBackdropMenu") as ContextMenu;
            movieListPanel.MovieDetailPanel.MoviePosterImage.ContextMenu = FindResource("MoviePosterMenu") as ContextMenu;
            movieListPanel.MovieDetailPanel.GenreListBox.ItemTemplate = FindResource("GenreMovieTemplate") as DataTemplate;
            movieListPanel.MovieDetailPanel.StudioListBox.ItemTemplate = FindResource("StudioMovieTemplate") as DataTemplate;
            movieListPanel.MovieDetailPanel.ActorsListBox.ItemTemplate = FindResource("ActorsMovieTemplate") as DataTemplate;
            movieListPanel.MovieDetailPanel.CrewListBox.ItemTemplate = FindResource("ActorsMovieTemplate") as DataTemplate;

            // Movies panel: movie-file gallery view.
            movieListPanel.MovieFilePanel.BackButton.Click += MovieFileBack;
            movieListPanel.MovieFilePanel.MovieFileBackdropImage.ContextMenu = FindResource("MovieFileBackdropMenu") as ContextMenu;
            movieListPanel.MovieFilePanel.MovieFilePosterImage.ContextMenu = FindResource("MovieFilePosterMenu") as ContextMenu;
            movieListPanel.MovieFilePanel.ProcessAllButton.Click += ProcessAllMovieFiles;
            movieListPanel.MovieFilePanel.StripAllButton.Click += StripAllMovieFiles;
            movieListPanel.MovieFilePanel.MovieFilesListBox.SelectionChanged += MovieFilesSelectionChanged;
            movieListPanel.MovieFilePanel.MovieFilesListBox.ItemTemplate = FindResource("MovieFilesTemplate") as DataTemplate;
            movieListPanel.MovieFilePanel.MovieFilesDetailsGrid.RowStyle = FindResource("dgMovieFilesDetailsRowStyle") as Style;
            movieListPanel.MovieFilePanel.MovieFilesDetailsGrid.ContextMenu = FindResource("MovieFilesDetailsMenu") as ContextMenu;

            // TV Shows panel: action-button row, search, master list.
            tvShowListPanel.ListPanel.ProcessAllButton.Click += ProcessAllTVShows;
            tvShowListPanel.ListPanel.StripAllButton.Click += StripAllTVShows;
            tvShowListPanel.ListPanel.FetchAllButton.Click += FetchAllTVShows;
            tvShowListPanel.ListPanel.ReloadAllButton.Click += ReloadAllTVShows;
            tvShowListPanel.ListPanel.SearchBox.Search += SearchTVShow;
            tvShowListPanel.ListPanel.ItemsListView.SelectionChanged += TVShowsSelectionChanged;
            tvShowListPanel.ListPanel.ItemsListView.ItemTemplate = FindResource("TVShowsTemplate") as DataTemplate;
            tvShowListPanel.KeyDown += TVSeriesKeyPressed;

            // TV Shows panel: series detail view. SaveButton is bound to ViewModel.SaveTVShowCommand
            // in TVShowDetailPanel.xaml instead of wired here - see TVShowListPanel's ViewModel DP.
            tvShowListPanel.TVShowDetailPanel.TVBackdropImage.ContextMenu = FindResource("SeriesBackdropMenu") as ContextMenu;
            tvShowListPanel.TVShowDetailPanel.TVBannerImage.ContextMenu = FindResource("SeriesBannerMenu") as ContextMenu;
            tvShowListPanel.TVShowDetailPanel.TVPosterImage.ContextMenu = FindResource("SeriesPosterMenu") as ContextMenu;
            tvShowListPanel.TVShowDetailPanel.GenreListBox.ItemTemplate = FindResource("GenreTVShowTemplate") as DataTemplate;
            tvShowListPanel.TVShowDetailPanel.NetworkListBox.ItemTemplate = FindResource("StudioTVShowTemplate") as DataTemplate;
            tvShowListPanel.TVShowDetailPanel.ActorsListBox.ItemTemplate = FindResource("ActorsTVShowTemplate") as DataTemplate;
            tvShowListPanel.TVShowDetailPanel.CrewListBox.ItemTemplate = FindResource("ActorsTVShowTemplate") as DataTemplate;

            // TV Shows panel: seasons gallery view.
            tvShowListPanel.TVShowSeasonsPanel.BackButton.Click += SeasonBack;
            tvShowListPanel.TVShowSeasonsPanel.SeasonBackdropImage.ContextMenu = FindResource("SeasonBackdropImageMenu") as ContextMenu;
            tvShowListPanel.TVShowSeasonsPanel.SeasonBannerImage.ContextMenu = FindResource("SeasonBannerImageMenu") as ContextMenu;
            tvShowListPanel.TVShowSeasonsPanel.SeasonPosterImage.ContextMenu = FindResource("SeasonPosterImageMenu") as ContextMenu;
            tvShowListPanel.TVShowSeasonsPanel.ProcessAllButton.Click += ProcessAllSeasons;
            tvShowListPanel.TVShowSeasonsPanel.StripAllButton.Click += StripAllSeasons;
            tvShowListPanel.TVShowSeasonsPanel.SeasonsListBox.SelectionChanged += SeasonsSelectionChanged;
            tvShowListPanel.TVShowSeasonsPanel.SeasonsListBox.ItemTemplate = FindResource("SeasonsTemplate") as DataTemplate;
            tvShowListPanel.TVShowSeasonsPanel.SeasonsDetailsGrid.RowStyle = FindResource("dgSeasonsDetailsRowStyle") as Style;
            tvShowListPanel.TVShowSeasonsPanel.SeasonsDetailsGrid.ContextMenu = FindResource("SeasonsDetailsMenu") as ContextMenu;

            // TV Shows panel: episodes gallery view. SaveButton is bound to
            // ViewModel.SaveEpisodeCommand in TVShowEpisodesPanel.xaml instead of wired here.
            // Its bindings are Season-level (BreadcrumbText, EpisodeCollection/...), but until OpenEpisodes gives it a
            // Season the panel would inherit the TV shows list's context, whose current item is a TVShow, and log a
            // binding error for every path. A local null stops that inheritance.
            tvShowListPanel.TVShowEpisodesPanel.DataContext = null;
            tvShowListPanel.TVShowEpisodesPanel.BackButton.Click += EpisodesBack;
            tvShowListPanel.TVShowEpisodesPanel.EpisodePosterImage.ContextMenu = FindResource("EpisodePosterImageMenu") as ContextMenu;
            tvShowListPanel.TVShowEpisodesPanel.ProcessAllButton.Click += ProcessAllEpisodes;
            tvShowListPanel.TVShowEpisodesPanel.StripAllButton.Click += StripAllEpisodes;
            tvShowListPanel.TVShowEpisodesPanel.EpisodesListBox.SelectionChanged += EpisodesSelectionChanged;
            tvShowListPanel.TVShowEpisodesPanel.EpisodesListBox.ItemTemplate = FindResource("EpisodesTemplate") as DataTemplate;
            tvShowListPanel.TVShowEpisodesPanel.EpisodesDetailsGrid.RowStyle = FindResource("dgEpisodesDetailsRowStyle") as Style;
            tvShowListPanel.TVShowEpisodesPanel.EpisodesDetailsGrid.ContextMenu = FindResource("EpisodesDetailsMenu") as ContextMenu;

            // Transcript panel: DataContext is set to TranscriptViewModel in the constructor;
            // SaveButton is bound to SaveTranscriptCommand in TranscriptPanel.xaml.

            // Application-wide single-operation gate (see IOperationsEngine.TryBeginOperation):
            // grey out every button/menu item that could start ANOTHER Process/Fetch/Strip/Change-*
            // operation while one is already running, on either the Movie or TV Show side. Reload
            // buttons and read-only actions (Open In Explorer, navigation, Remove Poster/Backdrop/
            // Banner, etc.) are deliberately excluded - browsing stays fully available.
            //
            // The gated MenuItems are declared inside Window.Resources ContextMenu entries (given
            // x:Name for readability/self-documentation), but WPF's markup compiler only generates
            // code-behind fields for named elements in the page's own compiled visual tree, not for
            // elements nested inside a resource - so each one is looked up here via FindResource +
            // its fixed Items index instead of a generated field.
            _operationGatedControls =
            [
                movieListPanel.ListPanel.ProcessAllButton, movieListPanel.ListPanel.StripAllButton, movieListPanel.ListPanel.FetchAllButton,
                movieListPanel.MovieFilePanel.ProcessAllButton, movieListPanel.MovieFilePanel.StripAllButton,
                tvShowListPanel.ListPanel.ProcessAllButton, tvShowListPanel.ListPanel.StripAllButton, tvShowListPanel.ListPanel.FetchAllButton,
                tvShowListPanel.TVShowSeasonsPanel.ProcessAllButton, tvShowListPanel.TVShowSeasonsPanel.StripAllButton,
                tvShowListPanel.TVShowEpisodesPanel.ProcessAllButton, tvShowListPanel.TVShowEpisodesPanel.StripAllButton,
                .. GatedMenuItems("UnsortedEpisodeCollectionMenu", 2, 3, 4),
                .. GatedMenuItems("MultipleSeriesMenu", 0, 1, 2),
                .. GatedMenuItems("SeriesMenu", 2, 3, 4),
                .. GatedMenuItems("SeriesPosterMenu", 0),
                .. GatedMenuItems("SeriesBackdropMenu", 0),
                .. GatedMenuItems("SeriesBannerMenu", 0),
                .. GatedMenuItems("MultipleSeasonsMenu", 0, 1),
                .. GatedMenuItems("SeasonsMenu", 2, 3),
                .. GatedMenuItems("SeasonsDetailsMenu", 2, 3),
                .. GatedMenuItems("MultipleEpisodesMenu", 0, 1, 2),
                .. GatedMenuItems("EpisodesMenu", 0, 1, 2),
                .. GatedMenuItems("EpisodesDetailsMenu", 0, 1, 2),
                .. GatedMenuItems("UnsortedFilesCollectionMenu", 0, 1, 2),
                .. GatedMenuItems("MultipleMoviesMenu", 0, 1, 2),
                .. GatedMenuItems("MoviePosterMenu", 0),
                .. GatedMenuItems("MovieBackdropMenu", 0),
                .. GatedMenuItems("MoviesMenu", 0, 1, 2),
                .. GatedMenuItems("MultipleMovieFilesMenu", 0, 1),
                .. GatedMenuItems("MovieFilesMenu", 0, 1),
                .. GatedMenuItems("MovieFilesDetailsMenu", 0, 1),
                .. GatedMenuItems("MovieFilePosterMenu", 0),
                .. GatedMenuItems("MovieFileBackdropMenu", 0, 1),
                .. GatedMenuItems("SeasonPosterImageMenu", 0),
                .. GatedMenuItems("SeasonBackdropImageMenu", 0),
                .. GatedMenuItems("SeasonBannerImageMenu", 0),
                .. GatedMenuItems("EpisodePosterImageMenu", 0),
                .. GatedMenuItems("ActorsMenu", 0, 2, 3),
                // Clear Naming Overrides: the bulk Tools items and every context-menu entry (last Items index each).
                mnuToolsClearTVOverrides, mnuToolsClearMovieOverrides,
                .. GatedMenuItems("SeriesMenu", 11),
                .. GatedMenuItems("MultipleSeriesMenu", 5),
                .. GatedMenuItems("MoviesMenu", 9),
                .. GatedMenuItems("MultipleMoviesMenu", 5),
            ];

            _operationsEngine.BusyChanged += busy =>
            {
                CommandManager.InvalidateRequerySuggested(); // File > Open / Save / Save As follow the same busy gate
                foreach (UIElement control in _operationGatedControls)
                {
                    control.IsEnabled = !busy;
                }
            };
        }

        // See _operationGatedControls' comment above for why this indexes into Items rather than
        // using a generated x:Name field.
        private IEnumerable<UIElement> GatedMenuItems(string contextMenuResourceKey, params int[] itemIndexes)
        {
            ContextMenu contextMenu = (ContextMenu)FindResource(contextMenuResourceKey);
            foreach (int index in itemIndexes)
            {
                yield return (UIElement)contextMenu.Items[index];
            }
        }

        private void WindowLoaded(object sender, RoutedEventArgs e)
        {
            InitializeBusinessStateFromSettings();
            StartTrackingPreset();

            TranscriptDockMode startupDockMode = Enum.TryParse(Properties.Settings.Default.TranscriptDockMode, out TranscriptDockMode parsedMode)
                ? parsedMode
                : TranscriptDockMode.Bottom;
            ApplyTranscriptDockMode(startupDockMode);
            SetCheckedTranscriptDockModeMenuItem(startupDockMode);

            ApplyAppFontSizeFromSettings(Properties.Settings.Default.AppFontSize);

            GalleryViewMode = Enum.TryParse(Properties.Settings.Default.GalleryViewMode, out GalleryViewMode parsedGalleryViewMode)
                ? parsedGalleryViewMode
                : GalleryViewMode.LargeIcons;

            // Keeps the View menu's checkmarks in step with where the Transcript panel actually is,
            // however it got there (our own menu/Settings code, the user dragging it, AvalonDock's own
            // pane context menu, auto-hide...). The anchorable's own PropertyChanged is the signal that
            // really fires for in-place moves - verified against AvalonDock 5.0.1 with a probe app:
            // Float(), DockAsDocument() and Hide() raise it (IsFloating, Parent, IsHidden), whereas
            // dockManager.LayoutChanged never fires for them (it only fires when the whole Layout
            // object is replaced, e.g. loading a saved layout - still hooked below for that case).
            // IsVisibleChanged, which this used to listen to, fires three times in the middle of
            // Float() before IsFloating has flipped, so a re-read there saw a half-moved panel and
            // left Floating unchecked; PropertyChanged(IsFloating) arrives last. The re-read is also
            // deferred (QueueDockModeMenuSync) so it only ever sees the finished state.
            transcriptAnchorable.PropertyChanged += TranscriptAnchorable_PropertyChanged;
            dockManager.LayoutChanged += DockManager_LayoutChanged;
            // AvalonDock floating windows default to OwnedByDockingManagerWindow=true, which uses a real
            // WPF Window.Owner relationship - and Windows always keeps an owned window above its owner in
            // z-order, so the main window could never be brought in front of a floating panel (e.g. the
            // Transcript panel undocked). This is the one event AvalonDock raises for every new floating
            // window regardless of cause (our own Float() calls, the user dragging a pane loose, etc.) -
            // dockManager.LayoutChanged does NOT fire for this (confirmed by decompiling AvalonDock 4.74.1
            // and re-confirmed against 5.0.1 with a probe app: it only fires when the whole Layout property
            // is replaced, e.g. loading a saved layout, never for in-place structural changes like
            // floating/docking a pane). It fires before the new window's Show()/OnLoaded, so setting the
            // property here means it never gets an Owner assigned in the first place, rather than assigning
            // then clearing one. Still needed on 5.0.1: the probe showed new floating windows still default
            // to OwnedByDockingManagerWindow=true (Owner = the main window) and ShowInTaskbar=false.
            dockManager.LayoutFloatingWindowControlCreated += DockManager_LayoutFloatingWindowControlCreated;
            ActivateTab(_selectedTabIndex);
        }

        private void DockManager_LayoutChanged(object? sender, EventArgs e) =>
            QueueDockModeMenuSync();

        private void TranscriptAnchorable_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName is "IsFloating" or "IsHidden" or "Parent")
            {
                QueueDockModeMenuSync();
            }
        }

        private bool _dockModeMenuSyncQueued;

        // A single Float()/DockAsDocument()/Hide() raises several of these notifications while AvalonDock
        // is still mid-move, so reading the mode inside the handler can see a half-moved panel. Coalesce
        // them into one re-read that runs after the move has finished.
        private void QueueDockModeMenuSync()
        {
            if (_dockModeMenuSyncQueued)
            {
                return;
            }

            _dockModeMenuSyncQueued = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                _dockModeMenuSyncQueued = false;
                SetCheckedTranscriptDockModeMenuItem(GetCurrentTranscriptDockMode());
            }));
        }

        private void DockManager_LayoutFloatingWindowControlCreated(object? sender, LayoutFloatingWindowControlCreatedEventArgs e)
        {
            e.LayoutFloatingWindowControl.OwnedByDockingManagerWindow = false;
            // ShowInTaskbar is hardcoded off by LayoutFloatingWindowControl's static constructor since
            // owned windows don't need it - restore it now that this one is independent, so it stays
            // reachable (taskbar/Alt+Tab) even if it ends up behind the main window.
            e.LayoutFloatingWindowControl.ShowInTaskbar = true;
        }

        public void ActivateTab(int tabIndex)
        {
            switch (tabIndex)
            {
                case 1:
                    docMovies.IsActive = true;
                    break;

                case 2:
                    docTVSeries.IsActive = true;
                    break;

                default:
                    transcriptAnchorable.IsActive = true;
                    break;
            }
        }

        private void WindowClosed(object sender, EventArgs e)
        {
            // Closing the window ends the program: stop what is running first.
            _operationsEngine.AbortAllThreads();
            SessionActivityStore.Current.SaveOnExit();
            _mediaScoutApp.Shutdown();
        }

        // The lists load once the window is on screen, so the first thing the user sees is the window, not a pause.
        private void WindowRendered(object sender, EventArgs e)
        {
            _windowRendered = true;
            LoadActiveTab();
        }

        #endregion

        #region Menu Routines

        private void FileExit(object sender, RoutedEventArgs e) =>
            this.Close();

        #region File menu: presets

        // The same Open / Save / Save As as the Settings dialog's Presets tab, over the same saved "current preset".
        private ViewModels.Settings.PresetWorkflow PresetWorkflow
        {
            get
            {
                if (_presetWorkflow is null)
                {
                    _presetWorkflow = new(
                        new ViewModels.Settings.UserSettingsStore(), new Services.SettingsInteraction(this), new Services.PresetService(),
                        SettingsBackupHelper.SyncToCanonicalBackup, _messenger);
                    _presetWorkflow.PresetOpened += (_, _) =>
                    {
                        InitializeBusinessStateFromSettings();
                        ApplyDisplaySettingsFromSettings();
                    };
                }

                return _presetWorkflow;
            }
        }

        private ViewModels.Settings.PresetWorkflow? _presetWorkflow;
        private DispatcherTimer? _presetChangedTimer;

        // The window title names the preset in force, with a * once the settings have been changed since it was saved or opened.
        // (It is bracketed, not "MediaScout - ...", which is reserved for the dialogs.) With no preset it stays plain.
        private void UpdateTitleForPreset()
        {
            ViewModels.Settings.PresetStatus status = PresetWorkflow.Status;
            Title = status.Preset is null
                ? DialogNames.MainTitle
                : DialogNames.MainTitleFor(status.Preset.Name, status.IsModified);
        }

        // Watches the settings a preset carries, so the title and the Presets panel notice an edit a moment after it is made.
        private void StartTrackingPreset()
        {
            _messenger.Register<MainWindow, ActivePresetChangedMessage>(this, (r, _) => r.UpdateTitleForPreset());

            _presetChangedTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            _presetChangedTimer.Tick += (_, _) =>
            {
                _presetChangedTimer.Stop();
                PresetWorkflow.NotifyChanged();
            };
            Properties.Settings.Default.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName is not null && PresetHelper.IncludedSettingNames.Contains(e.PropertyName))
                {
                    _presetChangedTimer.Stop();
                    _presetChangedTimer.Start();
                }
            };

            UpdateTitleForPreset();
        }

        // Settings must not change under a running Process / Fetch / Strip.
        private void FilePresetCanExecute(object sender, CanExecuteRoutedEventArgs e) => e.CanExecute = !_operationsEngine.IsBusy;

        private void FilePresetOpen(object sender, ExecutedRoutedEventArgs e) => PresetWorkflow.ChooseAndOpen();

        private void FilePresetSave(object sender, ExecutedRoutedEventArgs e) => PresetWorkflow.Save(PresetWorkflow.Current);

        private void FilePresetSaveAs(object sender, ExecutedRoutedEventArgs e) => PresetWorkflow.SaveAs(PresetWorkflow.Current);

        // Says where Save will go, so the menu is not a guess.
        private void FileMenuOpened(object sender, RoutedEventArgs e)
        {
            ViewModels.Settings.PresetStatus status = PresetWorkflow.Status;
            mnuFileSave.ToolTip = status.Preset is { IsBuiltIn: false } current
                ? $"Save your current settings to the preset \"{current.Name}\"" + (status.IsModified ? " (changed since it was saved)" : string.Empty)
                : status.Preset is { } builtIn
                    ? $"\"{builtIn.Name}\" is built in: Save makes a new preset from your current settings"
                    : "Save your current settings as a new preset (they do not match any saved preset)";
        }

        #endregion

        private IEnumerable<MenuItem> GetTranscriptDockModeMenuItems() => new[]
        {
            mnuViewTranscriptDockLeft,
            mnuViewTranscriptDockTop,
            mnuViewTranscriptDockRight,
            mnuViewTranscriptDockBottom,
            mnuViewTranscriptFloating,
            mnuViewTranscriptTabbed,
            mnuViewTranscriptHidden
        };

        private void SetCheckedTranscriptDockModeMenuItem(TranscriptDockMode mode)
        {
            string modeName = mode.ToString();
            foreach (MenuItem item in GetTranscriptDockModeMenuItems())
            {
                item.IsChecked = (string)item.Tag == modeName;
            }
        }

        private void ViewTranscriptDockMode(object sender, RoutedEventArgs e)
        {
            var mode = (TranscriptDockMode)Enum.Parse(typeof(TranscriptDockMode), (string)((MenuItem)sender).Tag);

            // Radio-style across all 7 items spanning both menu levels (Dock Location's 4 children plus
            // Floating/Tabbed/Hidden at the parent level): exactly one ends up checked. Set explicitly
            // here (rather than relying solely on DockManager_LayoutChanged) so the checkmark updates
            // immediately even when ApplyTranscriptDockMode no-ops because we're already in this mode.
            SetCheckedTranscriptDockModeMenuItem(mode);
            ApplyTranscriptDockMode(mode);

            // Deliberately transient/current-session-only: View menu selections are NOT persisted here.
            // Only the Settings dialog's own Dock Mode control writes the startup default to
            // Properties.Settings.Default.TranscriptDockMode.
        }

        // Called by SettingsDialog (via _owner, the same pattern as _owner.EmptyCache()/
        // _owner.InitializeBusinessStateFromSettings()) when the user changes the Dock Mode combo there -
        // applies it to the live session immediately, in keeping with how this app's other settings take
        // effect without requiring a restart, and keeps the View menu's checkmark in sync.
        internal void ApplyTranscriptDockModeFromSettings(TranscriptDockMode mode)
        {
            SetCheckedTranscriptDockModeMenuItem(mode);
            ApplyTranscriptDockMode(mode);
        }

        public static readonly DependencyProperty AppFontSizeProperty =
            DependencyProperty.Register(nameof(AppFontSize), typeof(double), typeof(MainWindow), new PropertyMetadata(14.0));

        public double AppFontSize
        {
            get => (double)GetValue(AppFontSizeProperty);
            set => SetValue(AppFontSizeProperty, value);
        }

        // Called by SettingsDialog when the user changes the single app-wide Font Size combo there -
        // same immediate-effect rationale as ApplyTranscriptDockModeFromSettings above. Every
        // text/tile/Cast-Crew consumer binds to this one property (RelativeSource AncestorType=Window,
        // some via FontSizeToScaleFactorConverter for image+text tiles), so setting it live-resizes
        // everything already on screen for free.
        internal void ApplyAppFontSizeFromSettings(double fontSize) =>
            AppFontSize = fontSize;

        // After a preset was opened or the settings were reset: the font size and Transcript dock mode they now hold take effect
        // straight away. The Transcript is only moved when the saved mode differs from where it is, so a preset that leaves the mode
        // alone does not disturb the layout. (Start Tab and Start Maximised apply at the next start, as they always do.)
        internal void ApplyDisplaySettingsFromSettings()
        {
            ApplyAppFontSizeFromSettings(Properties.Settings.Default.AppFontSize);
            if (Enum.TryParse(Properties.Settings.Default.TranscriptDockMode, out TranscriptDockMode mode) && mode != GetCurrentTranscriptDockMode())
            {
                ApplyTranscriptDockModeFromSettings(mode);
            }
        }

        // Windows-Explorer-style Large Icons/Small Icons/Details switch, shared by the Movie Files,
        // Seasons, and Episodes galleries (one GalleryViewModeSwitcher instance per panel, all bound
        // TwoWay to this one Window-level DP - see GalleryViewModeSwitcher.xaml). Unlike AppFontSize
        // (a passive value templates bind to directly), this needs an active callback: changing mode
        // must reassign each gallery's ItemTemplate and swap gallery/Details-grid Visibility, which
        // only imperative code can do (mirrors the existing single-/multi-select ItemTemplate swap in
        // MovieFilesSelectionChanged etc.).
        public static readonly DependencyProperty GalleryViewModeProperty =
            DependencyProperty.Register(nameof(GalleryViewMode), typeof(GalleryViewMode), typeof(MainWindow),
                new PropertyMetadata(GalleryViewMode.LargeIcons, OnGalleryViewModeChanged));

        public GalleryViewMode GalleryViewMode
        {
            get => (GalleryViewMode)GetValue(GalleryViewModeProperty);
            set => SetValue(GalleryViewModeProperty, value);
        }

        private static void OnGalleryViewModeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((MainWindow)d).ApplyGalleryViewMode((GalleryViewMode)e.NewValue);
        }

        // Picks MovieFilesTemplate/MultipleMovieFilesTemplate (Large) vs. their Small counterparts based on the
        // current GalleryViewMode - called both here and from MovieFilesSelectionChanged, so
        // switching Large<->Small while a multi-selection is active keeps the right multi-select
        // variant, and selecting/deselecting items while in Small mode stays in Small.
        private string GetMovieFilesTemplateKey(int selectedCount)
        {
            bool small = GalleryViewMode == GalleryViewMode.SmallIcons;
            return selectedCount > 1
                ? (small ? "MultipleMovieFilesSmallTemplate" : "MultipleMovieFilesTemplate")
                : (small ? "MovieFilesSmallTemplate" : "MovieFilesTemplate");
        }

        private string GetSeasonsTemplateKey(int selectedCount)
        {
            bool small = GalleryViewMode == GalleryViewMode.SmallIcons;
            return selectedCount > 1
                ? (small ? "MultipleSeasonsSmallTemplate" : "MultipleSeasonsTemplate")
                : (small ? "SeasonsSmallTemplate" : "SeasonsTemplate");
        }

        private string GetEpisodesTemplateKey(int selectedCount)
        {
            bool small = GalleryViewMode == GalleryViewMode.SmallIcons;
            return selectedCount > 1
                ? (small ? "MultipleEpisodesSmallTemplate" : "MultipleEpisodesTemplate")
                : (small ? "EpisodesSmallTemplate" : "EpisodesTemplate");
        }

        // Applies the view mode to all three galleries: reassigns ItemTemplate (Large/Small, honoring
        // whatever's currently selected) and swaps each gallery ListBox against its Details DataGrid.
        // Called from OnGalleryViewModeChanged (live changes, e.g. the switcher control or Settings
        // dialog) and once at startup from WindowLoaded.
        internal void ApplyGalleryViewMode(GalleryViewMode mode)
        {
            Properties.Settings settings = Properties.Settings.Default;
            settings.GalleryViewMode = mode.ToString();
            settings.Save();

            bool details = mode == GalleryViewMode.Details;
            Visibility galleryVisibility = details ? Visibility.Collapsed : Visibility.Visible;
            Visibility detailsVisibility = details ? Visibility.Visible : Visibility.Collapsed;

            ListBox movieFilesList = movieListPanel.MovieFilePanel.MovieFilesListBox;
            movieFilesList.ItemTemplate = FindResource(GetMovieFilesTemplateKey(movieFilesList.SelectedItems.Count)) as DataTemplate;
            movieFilesList.Visibility = galleryVisibility;
            movieListPanel.MovieFilePanel.MovieFilesDetailsGrid.Visibility = detailsVisibility;

            ListBox seasonsList = tvShowListPanel.TVShowSeasonsPanel.SeasonsListBox;
            seasonsList.ItemTemplate = FindResource(GetSeasonsTemplateKey(seasonsList.SelectedItems.Count)) as DataTemplate;
            seasonsList.Visibility = galleryVisibility;
            tvShowListPanel.TVShowSeasonsPanel.SeasonsDetailsGrid.Visibility = detailsVisibility;

            ListBox episodesList = tvShowListPanel.TVShowEpisodesPanel.EpisodesListBox;
            episodesList.ItemTemplate = FindResource(GetEpisodesTemplateKey(episodesList.SelectedItems.Count)) as DataTemplate;
            episodesList.Visibility = galleryVisibility;
            tvShowListPanel.TVShowEpisodesPanel.EpisodesDetailsGrid.Visibility = detailsVisibility;
        }


        // Reports transcriptAnchorable's actual current placement, so ApplyTranscriptDockMode can no-op
        // when asked to re-apply the mode it's already in. This matters because several AvalonDock
        // operations are NOT idempotent when invoked on an already-placed anchorable: DockAsDocument(),
        // for one, does not check whether it's already docked as the very tab it's about to add itself
        // as - it re-adds itself to a LayoutDocumentPane it may already be a child of, and because a
        // redundant re-add updates PreviousContainer to point back at that same pane, a *second*
        // redundant call takes DockAsDocument()'s Dock()-restore branch instead, which inserts another
        // reference of the same content at a remembered index without first removing the existing one -
        // producing a visible duplicate tab. Float() carries the same class of risk (repeated floating
        // could in principle spawn another floating window). Guarding on the actual current mode avoids
        // relying on each AvalonDock method's own idempotency (or lack of it) case by case. Re-checked
        // against AvalonDock 5.0.1 with a probe app: repeated DockAsDocument() still duplicates the
        // tab (three calls left three copies in the document pane), so the guard is still needed.
        private TranscriptDockMode GetCurrentTranscriptDockMode()
        {
            if (transcriptAnchorable.IsHidden)
            {
                return TranscriptDockMode.Hidden;
            }
            if (transcriptAnchorable.IsFloating)
            {
                return TranscriptDockMode.Floating;
            }
            if (transcriptAnchorable.Parent is LayoutDocumentPane)
            {
                return TranscriptDockMode.Tabbed;
            }
            if (transcriptAnchorable.Parent is LayoutAnchorablePane pane && !pane.IsHostedInFloatingWindow)
            {
                switch (pane.GetSide())
                {
                    case AnchorSide.Left: return TranscriptDockMode.Left;
                    case AnchorSide.Top: return TranscriptDockMode.Top;
                    case AnchorSide.Right: return TranscriptDockMode.Right;
                    case AnchorSide.Bottom: return TranscriptDockMode.Bottom;
                }
            }
            return TranscriptDockMode.Bottom; // unreached in practice - every other case above is exhaustive for this app's layout
        }

        private void ApplyTranscriptDockMode(TranscriptDockMode mode)
        {
            if (mode == GetCurrentTranscriptDockMode())
            {
                return;
            }

            if (mode == TranscriptDockMode.Hidden)
            {
                transcriptAnchorable.Hide();
                return;
            }

            // Ensure visible before repositioning/floating/tabbing - Show() only works while IsHidden is true.
            if (transcriptAnchorable.IsHidden)
            {
                transcriptAnchorable.Show();
            }

            switch (mode)
            {
                case TranscriptDockMode.Left:
                    MoveTranscriptAnchorableToSide(AnchorSide.Left, new GridLength(320));
                    break;
                case TranscriptDockMode.Right:
                    MoveTranscriptAnchorableToSide(AnchorSide.Right, new GridLength(320));
                    break;
                case TranscriptDockMode.Top:
                    MoveTranscriptAnchorableToSide(AnchorSide.Top, new GridLength(150));
                    break;
                case TranscriptDockMode.Bottom:
                    MoveTranscriptAnchorableToSide(AnchorSide.Bottom, new GridLength(150));
                    break;
                case TranscriptDockMode.Floating:
                    PositionTranscriptFloatingWindowIfUnset();
                    transcriptAnchorable.Float();
                    break;
                case TranscriptDockMode.Tabbed:
                    transcriptAnchorable.DockAsDocument();
                    break;
            }
        }

        // A floating window with no FloatingLeft/FloatingTop is opened at the top-left corner of the
        // screen (confirmed on AvalonDock 4.74.1 and 5.0.1), straight over the main window's title bar
        // and menu. So the first time it floats, put it across the bottom of the docking area, inset a
        // little, where the docked Transcript normally sits. After that AvalonDock remembers wherever the
        // user last left it (it writes the window's position back to these properties), so a non-zero
        // position is left alone.
        private void PositionTranscriptFloatingWindowIfUnset()
        {
            if (transcriptAnchorable.FloatingLeft != 0 || transcriptAnchorable.FloatingTop != 0)
            {
                return;
            }

            PresentationSource? source = PresentationSource.FromVisual(dockManager);
            if (source?.CompositionTarget is null || dockManager.ActualWidth <= 0 || dockManager.ActualHeight <= 0)
            {
                return;
            }

            // FloatingLeft/Top are in device-independent units; PointToScreen returns device pixels.
            Point origin = source.CompositionTarget.TransformFromDevice.Transform(dockManager.PointToScreen(new Point(0, 0)));
            const double inset = 16;
            double width = Math.Max(300, dockManager.ActualWidth - (2 * inset));
            double height = Math.Min(220, Math.Max(120, dockManager.ActualHeight / 3));

            transcriptAnchorable.FloatingWidth = width;
            transcriptAnchorable.FloatingHeight = height;
            transcriptAnchorable.FloatingLeft = origin.X + inset;
            transcriptAnchorable.FloatingTop = origin.Y + dockManager.ActualHeight - height - inset;
        }

        // Reimplements the pane-placement half of LayoutAnchorable.AddToLayout (which itself cannot be
        // called on an already-placed anchorable - it throws if the anchorable is already visible/hidden,
        // which transcriptAnchorable always is, since it's declared once in XAML and never removed from
        // the tree). Searches the whole layout for an existing LayoutAnchorablePane on the requested side
        // and reparents into it (LayoutAnchorablePane.Children auto-detaches an already-parented item,
        // the same mechanism AvalonDock's own drag/drop redocking uses internally); otherwise builds one,
        // wrapping/splitting dockManager.Layout's RootPanel by orientation exactly as AddToLayout does.
        // AvalonDock's Root.CollectGarbage() may have pruned the original XAML-declared bottom pane once
        // emptied by a prior move, so "found" vs "not found" is handled uniformly for every side.
        // AvalonDock 5.0.1 adds LayoutAnchorable.RemoveFromLayout(), but RemoveFromLayout() followed by
        // AddToLayout(...) still throws InvalidOperationException from every starting state (probe app,
        // 11-Nov-2026), so this stays hand-rolled.
        private void MoveTranscriptAnchorableToSide(AnchorSide side, GridLength defaultPaneSize)
        {
            // Exclude panes hosted in a floating window: LayoutAnchorablePane.GetSide() has no LayoutPanel
            // ancestor to inspect for those (a floating window's content sits outside RootPanel entirely),
            // so it falls back to returning AnchorSide.Right unconditionally - which would otherwise make
            // "Dock Right" mistake the anchorable's own floating-window pane for an existing Right pane
            // and no-op instead of actually docking it. (Still true on 5.0.1: GetSide() on a floating pane
            // returns Right.)
            LayoutAnchorablePane? existingPane = dockManager.Layout.Descendents()
                .OfType<LayoutAnchorablePane>()
                .Where(p => !p.IsHostedInFloatingWindow)
                .FirstOrDefault(p => p.GetSide() == side);

            if (existingPane != null)
            {
                if (existingPane != transcriptAnchorable.Parent)
                {
                    existingPane.Children.Add(transcriptAnchorable);
                }
                return;
            }

            bool horizontal = side == AnchorSide.Left || side == AnchorSide.Right;
            LayoutAnchorablePane newPane = new(transcriptAnchorable);
            if (horizontal)
            {
                newPane.DockWidth = defaultPaneSize;
            }
            else
            {
                newPane.DockHeight = defaultPaneSize;
            }

            LayoutPanel rootPanel = dockManager.Layout.RootPanel;
            if (rootPanel == null)
            {
                rootPanel = new LayoutPanel { Orientation = horizontal ? Orientation.Horizontal : Orientation.Vertical };
                dockManager.Layout.RootPanel = rootPanel;
            }

            Orientation wantOrientation = horizontal ? Orientation.Horizontal : Orientation.Vertical;
            if (rootPanel.Orientation != wantOrientation && rootPanel.ChildrenCount > 1)
            {
                rootPanel = new LayoutPanel(rootPanel);
                dockManager.Layout.RootPanel = rootPanel;
            }
            rootPanel.Orientation = wantOrientation;

            bool insertFirst = side == AnchorSide.Left || side == AnchorSide.Top;
            if (insertFirst)
            {
                rootPanel.Children.Insert(0, newPane);
            }
            else
            {
                rootPanel.Children.Add(newPane);
            }
        }

        private void ViewClearSessionBadges(object sender, RoutedEventArgs e) => SessionActivityStore.Current.Clear();

        private void ViewStatusBar(object sender, RoutedEventArgs e) =>
            statusBar.Visibility = mnuViewStatusBar.IsChecked ? Visibility.Visible : Visibility.Collapsed;

        private void ToolsSettings(object sender, RoutedEventArgs e)
        {
            SettingsDialog settingsDialog = _dialogFactories.SettingsDialogFactory.Create(this);
            settingsDialog.Owner = this;
            settingsDialog.ShowDialog();
        }

        #endregion

        #region Loads business state derived from the user configuration file (Settings dialog owns its own controls)

        internal void InitializeBusinessStateFromSettings()
        {
            _allowedFileTypes = [.. AllowedFileTypes.Parse(Properties.Settings.Default.AllowedFileTypes)];

            // Also runs after a full settings reset, which can switch the session badges off.
            _messenger.Send(new SessionBadgeSettingsChangedMessage());

            if (Directory.Exists(Properties.Settings.Default.TVDropBoxLocation))
            {
                SetTVFSWatcherEnabled(Properties.Settings.Default.TVFSWatcher);
            }

            if (Directory.Exists(Properties.Settings.Default.MovieDropBoxLocation))
            {
                SetMovieFSWatcherEnabled(Properties.Settings.Default.MovieFSWatcher);
            }
        }

        internal void SetTVFSWatcherEnabled(bool enabled) => _dropBoxMonitor.SetTVEnabled(enabled);

        internal void SetMovieFSWatcherEnabled(bool enabled) => _dropBoxMonitor.SetMovieEnabled(enabled);

        internal void OnTVDropBoxPathChanged(string newPath) => _dropBoxMonitor.TVPathChanged(newPath);

        internal void OnMovieDropBoxPathChanged(string newPath) => _dropBoxMonitor.MoviePathChanged(newPath);

        internal void MarkTVFoldersChanged() => _resetTVfolder = true;

        internal void MarkMovieFoldersChanged() => _resetMoviefolder = true;

        internal void RefreshAllowedFileTypes()
        {
            _allowedFileTypes = [.. AllowedFileTypes.Parse(Properties.Settings.Default.AllowedFileTypes)];
            (_resetTVfolder, _resetMoviefolder) = (true, true);
        }

        internal void EmptyCache()
        {
            if (AppMessageBox.Show("Are you sure you want to clear the cache?", MessageCaptions.ClearCache, MessageBoxButton.YesNo, MessageBoxImage.Exclamation, MessageBoxResult.No) != MessageBoxResult.Yes)
            {
                return;
            }

            Message(String.Format("Directory: {0}", _cacheDirectory), MediaScoutMessage.MessageType.Task, Models.TranscriptContext.None);
            foreach (DirectoryInfo cacheFolder in new DirectoryInfo(_cacheDirectory).GetDirectories())
            {
                // Each cache folder is emptied and then put back, because the caches expect their folder to exist.
                StripHelper.StripDirectory(cacheFolder.Name, cacheFolder.FullName, Message);
                Directory.CreateDirectory(cacheFolder.FullName);
            }

            Message("Done", MediaScoutMessage.MessageType.Task, Models.TranscriptContext.None);
        }

        internal void OpenCacheFolder() =>
            ExplorerHelper.OpenFolder(_cacheDirectory);

        #endregion

        #region Thread Completeion Handlers

        // Forwarding wrapper over IOperationsEngine (Services/OperationsEngine.cs), kept public so
        // MediaScoutApp.cs's single-instance pipe-command handler (Cancel All JumpList item) can
        // still reach it without a full MainWindow reference.
        public void AbortAllThreads() => _operationsEngine.AbortAllThreads();

        // The engine has already taken the operation off its list and written the outcome to the transcript; this only
        // clears the "Loading ..." flags that belong to the two list view models.
        private void OnOperationCompleted(AsyncOperation? thread, string? reason, bool reset)
        {
            switch (thread?.Name)
            {
                case "Loading TV Shows":
                    _tvShowListViewModel.IsLoadingTVShows = false;
                    if (_tvShowObservableCollection.Any())
                    {
                        tvShowListPanel.ListPanel.SearchBox.Focus();
                    }

                    break;

                case "Loading Movies":
                    _movieListViewModel.IsLoadingMovies = false;
                    if (_movieObservableCollection.Any())
                    {
                        movieListPanel.ListPanel.SearchBox.Focus();
                    }

                    break;
            }
        }


        // After processing, an item is rebuilt from what is now on disk: taken out of its list and a fresh one put in its place, unless
        // it was removed. The item may already be gone from the list (an earlier change for the same item swapped it), which leaves
        // nothing to do - looking it up again would otherwise throw and abort an operation that had just succeeded.
        private static void Rebuild<T>(IList<T> items, T item, bool isRemoved, Func<T, T?> build) where T : class
        {
            int index = items.IndexOf(item);
            if (index < 0)
            {
                return;
            }

            items.RemoveAt(index);
            if (!isRemoved && build(item) is { } replacement)
            {
                items.Insert(index, replacement);
            }
        }

        private void RebuildTVShow(TVShow tvShow, bool isRemoved)
        {
            ListBox list = tvShowListPanel.ListPanel.ItemsListView;
            list.SelectedIndex = -1;
            Rebuild(_tvShowObservableCollection, tvShow, isRemoved, shown =>
            {
                if (!Directory.Exists(shown.FolderPath))
                {
                    // Renamed or deleted outside MediaScout since the list was loaded: there is nothing to rebuild from (a new TVShow
                    // would throw reading its folder and take the app down), so drop the row and say why.
                    Message(String.Format("\"{0}\" is no longer at {1} - it was renamed or deleted outside MediaScout. Use Reload All to pick up its new name.", shown.FolderName, shown.FolderPath), MediaScoutMessage.MessageType.Warning, Models.TranscriptContext.None);
                    return null;
                }

                return new TVShow(shown.FolderPath!, new DirectoryInfo(shown.FolderPath!).Name, shown.IsUnsortedEpisodeCollection);
            });
            list.SelectedIndex = _tvShowListViewModel.SelectedTVShowIndex;
        }

        private void RebuildSeason(Season season, bool isRemoved)
        {
            TVShow tvShow = season.TVShow!;
            ListBox list = tvShowListPanel.TVShowSeasonsPanel.SeasonsListBox;
            list.SelectedIndex = -1;
            if (_tvShowObservableCollection.Contains(tvShow))
            {
                Rebuild(tvShow.SeasonCollection!, season, isRemoved, shown =>
                    Directory.Exists(shown.FolderPath) ? new Season(shown.FolderPath!, shown.Name!, tvShow, shown.IsUnsortedEpisodeCollection) : null);
            }

            list.SelectedIndex = _tvShowListViewModel.SelectedSeasonIndex;
        }

        private void RebuildEpisode(Episode episode, bool isRemoved)
        {
            Season season = episode.Season!;
            ListBox list = tvShowListPanel.TVShowEpisodesPanel.EpisodesListBox;
            list.SelectedIndex = -1;
            Rebuild(season.EpisodeCollection!, episode, isRemoved, shown => new Episode(shown.FilePath!, shown.Name!, season));
            list.SelectedIndex = _tvShowListViewModel.SelectedEpisodeIndex;
        }

        private void RebuildMovie(Movie movie, bool isRemoved)
        {
            ListBox list = movieListPanel.ListPanel.ItemsListView;
            list.SelectedIndex = -1;
            Rebuild(_movieObservableCollection, movie, isRemoved, shown =>
            {
                if (!Directory.Exists(shown.FolderPath))
                {
                    // Same as RebuildTVShow: the folder moved or vanished outside MediaScout, so drop the row instead of rebuilding it.
                    Message(String.Format("\"{0}\" is no longer at {1} - it was renamed or deleted outside MediaScout. Use Reload All to pick up its new name.", shown.FolderName, shown.FolderPath), MediaScoutMessage.MessageType.Warning, Models.TranscriptContext.None);
                    return null;
                }

                return new Movie(shown.FolderPath!, new DirectoryInfo(shown.FolderPath!).Name, shown.IsUnsortedFileCollection);
            });
            list.SelectedIndex = _movieListViewModel.SelectedMovieIndex;
        }

        // Finds the library item that a processing operation actually moved files into (either
        // an already-listed item's folder, or a brand-new one) and either refreshes it in place
        // via the same rebuild-from-disk path Reload uses, or adds it to the list for the first
        // time. Needed because processing an Unsorted file/episode, or reassigning an
        // already-sorted item to a title that collides with another, moves files on disk without
        // the destination's in-memory ObservableCollection entry ever being told.
        private void RebuildMovieFile(MovieFile movieFile, bool isRemoved)
        {
            Movie movie = movieFile.Movie!;
            ListBox list = movieListPanel.MovieFilePanel.MovieFilesListBox;
            list.SelectedIndex = -1;
            if (_movieObservableCollection.Contains(movie))
            {
                Rebuild(movie.MovieFileCollection!, movieFile, isRemoved, shown => new MovieFile(shown.FilePath!, shown.Name!, movie));
            }

            list.SelectedIndex = _movieListViewModel.SelectedMovieFileIndex;
        }

        private void RefreshActorThumb(Person person) =>
            person.RefreshThumbPath();

        #endregion

        #region Reload TV and Movie Button Click Routines

        private void ReloadSelectedTV(object sender, RoutedEventArgs e) => RebuildTVShow(_tvShowListViewModel.SelectedTVShow!, false);

        // Rebuilding replaces items in the list, so it walks a copy of it.
        private void ReloadSelectedTVs(object sender, RoutedEventArgs e)
        {
            foreach (TVShow tvShow in _tvShowObservableCollection.ToList())
            {
                RebuildTVShow(tvShow, false);
            }
        }

        private void ReloadAllTVShows(object sender, RoutedEventArgs e) => LoadTVShows();

        private void ReloadSelectedMovie(object sender, RoutedEventArgs e) => RebuildMovie(_movieListViewModel.SelectedMovie!, false);

        private void ReloadSelectedMovies(object sender, RoutedEventArgs e)
        {
            foreach (Movie movie in _movieObservableCollection.ToList())
            {
                RebuildMovie(movie, false);
            }
        }

        private void ReloadAllMovies(object sender, RoutedEventArgs e) => LoadMovies();

        #endregion


        #region Cancel Button Routines

        #region Set/Show/Hide Cancel Button Routines

        private void SetCancelButtons() => _operationsEngine.SetCancelButtons();

        // The window's taskbar thumbnail offers Pause, Cancel and Cancel All while an operation runs, shown and hidden together with the
        // cancel bar.
        private ThumbButtonInfo PauseThumbButtonInfo = null!;

        private void SetUpTaskbarButtons()
        {
            ThumbButtonInfo ThumbButton(string description, string picture, EventHandler click, bool dismissWhenClicked)
            {
                ThumbButtonInfo button = new()
                {
                    Description = description,
                    ImageSource = new BitmapImage(new Uri($"pack://application:,,,/MediaScout;component/Resources/Raster/{picture}")),
                    DismissWhenClicked = dismissWhenClicked,
                };
                button.Click += click;
                BindingOperations.SetBinding(button, ThumbButtonInfo.VisibilityProperty, new Binding(nameof(Visibility)) { Source = mnuCancelBar });
                return button;
            }

            PauseThumbButtonInfo = ThumbButton("Pause", "pause.png", PauseThumbButtonInfo_Click, dismissWhenClicked: true);
            TaskbarItemInfo = new TaskbarItemInfo
            {
                ThumbnailClipMargin = new Thickness(8, 35, 8, 8),
                ThumbButtonInfos =
                [
                    PauseThumbButtonInfo,
                    ThumbButton("Cancel", "cancel.png", CancelThumbButtonInfo_Click, dismissWhenClicked: false),
                    ThumbButton("Cancel All", "cancel.png", CancelAllThumbButtonInfo_Click, dismissWhenClicked: false),
                ],
            };
        }

        #endregion

        // Puts the operation bar's state on the window: the taskbar overlay and progress, and the Pause / Resume look of the
        // button and the taskbar thumbnail button. Raised from whichever thread changed it (the directory scans report
        // progress from a background task), so it hops to the window's own thread first.
        private void ApplyOperationBar(string? property) => RunOnUiThread(DispatcherPriority.Send, () =>
        {
            switch (property)
            {
                case nameof(OperationBarViewModel.IsVisible):
                    TaskbarItemInfo.Overlay = _operationBar.IsVisible ? (BitmapSource)FindResource("imgoverlay") : null;
                    break;

                case nameof(OperationBarViewModel.IsPaused):
                    // While paused the button offers to resume, and while running it offers to pause.
                    bool paused = _operationBar.IsPaused;
                    PauseThumbButtonInfo.Description = paused ? "Play" : "Pause";
                    PauseThumbButtonInfo.ImageSource = (BitmapImage)Resources[paused ? "PlayImage" : "PauseImage"];
                    txtBtnPause.Text = paused ? "_Resume" : "_Pause";
                    imgBtnPause.Source = (BitmapImage)Resources[paused ? "ResumeIconImage" : "PauseIconImage"];
                    break;

                case nameof(OperationBarViewModel.ProgressState):
                    TaskbarItemInfo.ProgressState = _operationBar.ProgressState;
                    break;

                case nameof(OperationBarViewModel.ProgressValue):
                    TaskbarItemInfo.ProgressValue = _operationBar.ProgressValue;
                    break;
            }
        });

        private void CancelAll(object sender, RoutedEventArgs e) => _operationsEngine.AbortAllThreads();

        private void CancelAllThumbButtonInfo_Click(object? sender, EventArgs e) => _operationsEngine.AbortAllThreads();

        public void CancelOperation(AsyncOperation thread) => _operationsEngine.CancelOperation(thread);

        public void CancelCurrentItem(AsyncOperation? thread) => _operationsEngine.CancelCurrentItem(thread);

        private void CancelHandler(object sender, RoutedEventArgs e) =>
            CancelCurrentItem(null);

        private void CancelThumbButtonInfo_Click(object? sender, EventArgs e) =>
            CancelCurrentItem(null);

        private void PauseHandler(object sender, RoutedEventArgs e) =>
            TogglePause();

        private void PauseThumbButtonInfo_Click(object? sender, EventArgs e) =>
            TogglePause();

        public void TogglePause() => _operationsEngine.TogglePause();

        #endregion

        #region Focus Set Routines

        private void FocusTVShowTile() => FocusSelectedTile(tvShowListPanel.ListPanel.ItemsListView, _tvShowListViewModel.SelectedTVShowIndex);

        private void FocusSeasonTile() => FocusSelectedTile(tvShowListPanel.TVShowSeasonsPanel.SeasonsListBox, _tvShowListViewModel.SelectedSeasonIndex);

        private void FocusEpisodeTile() => FocusSelectedTile(tvShowListPanel.TVShowEpisodesPanel.EpisodesListBox, _tvShowListViewModel.SelectedEpisodeIndex);

        private void FocusMovieTile() => FocusSelectedTile(movieListPanel.ListPanel.ItemsListView, _movieListViewModel.SelectedMovieIndex);

        private void FocusMovieFileTile() => FocusSelectedTile(movieListPanel.MovieFilePanel.MovieFilesListBox, _movieListViewModel.SelectedMovieFileIndex);

        // Selects the first item when nothing is selected, then selects and focuses the tile at the remembered index once the tiles
        // exist, so the keyboard picks up where the user left off.
        private static void FocusSelectedTile(ListBox list, int index)
        {
            if (list.SelectedIndex == -1)
            {
                list.SelectedIndex = 0;
            }

            if (list.Items.Count > 0
                && list.ItemContainerGenerator.Status == GeneratorStatus.ContainersGenerated
                && list.ItemContainerGenerator.ContainerFromIndex(index) is ListBoxItem tile)
            {
                tile.IsSelected = true;
                tile.Focus();
            }
        }

        #endregion

        #region Tab Selection and Keyboard Routines

        private void TVSeriesKeyPressed(object sender, KeyEventArgs e)
        {
            TVShowDetailView view = _tvShowListViewModel.CurrentView;
            bool onShow = view == TVShowDetailView.Detail;
            bool hasOpenTarget = onShow ? _tvShowListViewModel.SelectedTVShow != null : _tvShowListViewModel.SelectedSeason != null;
            bool hasStripTarget = onShow
                ? tvShowListPanel.ListPanel.ItemsListView.SelectedItem != null
                : tvShowListPanel.TVShowSeasonsPanel.SeasonsListBox.SelectedItem != null;

            switch (LibraryKeys.ForTV(e.Key, OnlyCtrlHeld, view, hasOpenTarget, hasStripTarget))
            {
                case LibraryKeyAction.FocusSearch:
                    tvShowListPanel.ListPanel.SearchBox.Focus();
                    break;
                case LibraryKeyAction.OpenSelected when onShow:
                    OpenSeasons();
                    break;
                case LibraryKeyAction.OpenSelected:
                    OpenEpisodes();
                    break;
                case LibraryKeyAction.StripSelected when onShow:
                    StripSelectedTV(null, null);
                    break;
                case LibraryKeyAction.StripSelected:
                    StripSelectedSeason(null, null);
                    break;
                case LibraryKeyAction.GoUp when view == TVShowDetailView.Seasons:
                    OpenTVShowDetail();
                    break;
                case LibraryKeyAction.GoUp:
                    OpenSeasons();
                    break;
            }
        }

        private void MoviesKeyPressed(object sender, KeyEventArgs e)
        {
            MovieDetailView view = _movieListViewModel.CurrentView;

            switch (LibraryKeys.ForMovies(e.Key, OnlyCtrlHeld, view, _movieListViewModel.SelectedMovie != null))
            {
                case LibraryKeyAction.FocusSearch:
                    movieListPanel.ListPanel.SearchBox.Focus();
                    break;
                case LibraryKeyAction.OpenSelected:
                    OpenMovieFiles();
                    break;
                case LibraryKeyAction.StripSelected when view == MovieDetailView.Detail:
                    StripSelectedMovie(null, null);
                    break;
                case LibraryKeyAction.StripSelected:
                    StripSelectedMovieFile(null, null);
                    break;
                case LibraryKeyAction.GoUp:
                    OpenMovieDetail();
                    break;
            }
        }

        private static bool OnlyCtrlHeld => Keyboard.Modifiers == ModifierKeys.Control;

        private void DockActiveContentChanged(object sender, EventArgs e)
        {
            UpdateStatusBarActiveSection();
            if (!_windowRendered)
            {
                return;
            }

            LoadActiveTab();
        }

        // Split out from LoadActiveTab so the status bar's label/counts stay in sync with
        // the active AvalonDock document even before _windowRendered gates the first reload -
        // it's a cheap, side-effect-free recompute over already-loaded collections, not a
        // reload trigger.
        private void UpdateStatusBarActiveSection()
        {
            if (dockManager.ActiveContent == tvShowListPanel)
            {
                _statusBarViewModel.SetActiveSection(StatusBarSection.TVShows);
            }
            else if (dockManager.ActiveContent == movieListPanel)
            {
                _statusBarViewModel.SetActiveSection(StatusBarSection.Movies);
            }
            else if (dockManager.ActiveContent == transcriptPanel)
            {
                _statusBarViewModel.SetActiveSection(StatusBarSection.Transcript);
            }
            // else: ActiveContent isn't set yet (startup) - leave the status bar showing
            // whichever section was active before.
        }

        private void LoadActiveTab()
        {
            //Find out what pane is active. If the program is just loading up, the docking manager might not be
            //generated or have an active pane yet, so we have to take into account a "null" scenario.
            if (dockManager.ActiveContent == tvShowListPanel)
            {
                LoadTVShowsIfNeeded();
            }
            else if (dockManager.ActiveContent == movieListPanel)
            {
                LoadMoviesIfNeeded();
            }
        }

        private void ActivateTranscriptPanel() =>
            transcriptAnchorable.IsActive = true;

        #endregion
        #region Taskbar Progress Status Routines

        #endregion

        #region Loading TV and Movie Routines

        private void LoadTVShowsIfNeeded()
        {
            // The TV folders have to be set before there is anything to load.
            if (Properties.Settings.Default.TVFolders is not { Count: > 0 })
            {
                if (_tvShowObservableCollection.Any())
                {
                    _tvShowObservableCollection.Clear();
                    _tvShowListViewModel.CurrentView = TVShowDetailView.List;
                    ShowNoTVShowImages();
                }

                return;
            }

            if (!_windowRendered || (_tvShowObservableCollection.Any() && !_resetTVfolder))
            {
                return;
            }

            _resetTVfolder = false;
            LoadTVShows();
            tvShowListPanel.DataContext = _tvShowListViewModel.TVShowsView;
        }

        // The detail panel has no picture to show when no show is selected.
        private void ShowNoTVShowImages()
        {
            UpdateTVPoster(null, TVShowPosterType.Banner);
            UpdateTVPoster(null, TVShowPosterType.Poster);
            UpdateTVPoster(null, TVShowPosterType.Backdrop);
        }

        // Forwards to TVShowListViewModel.ReloadAllTVShowsCommand, which now owns this collection
        // and the load algorithm. Kept as a same-named/-signature method so LoadTVShowsIfNeeded and
        // ReloadAllTVShows didn't need to change.
        private async void LoadTVShows() => await _tvShowListViewModel.ReloadAllTVShowsCommand.ExecuteAsync(null);

        private void LoadMoviesIfNeeded()
        {
            // The movie folders have to be set before there is anything to load.
            if (Properties.Settings.Default.MovieFolders is not { Count: > 0 })
            {
                if (_movieObservableCollection.Any())
                {
                    _movieObservableCollection.Clear();
                    _movieListViewModel.CurrentView = MovieDetailView.List;
                    ShowNoMovieImages();
                }

                return;
            }

            if (_movieObservableCollection.Any() && !_resetMoviefolder)
            {
                return;
            }

            _resetMoviefolder = false;
            LoadMovies();
            movieListPanel.DataContext = _movieListViewModel.MoviesView;
        }

        // The detail panel has no picture to show when no movie is selected.
        private void ShowNoMovieImages()
        {
            UpdateMoviePoster(null, MoviePosterType.Poster);
            UpdateMoviePoster(null, MoviePosterType.Backdrop);
        }

        // Forwards to MovieListViewModel.ReloadAllMoviesCommand, which now owns this collection
        // and the load algorithm. Kept as a same-named/-signature method so LoadMoviesIfNeeded and
        // ReloadAllMovies didn't need to change.
        private async void LoadMovies() => await _movieListViewModel.ReloadAllMoviesCommand.ExecuteAsync(null);

        #endregion

        #region Open In Explorer Routines

        private void OpenTVShow(object sender, RoutedEventArgs e) =>
            ExplorerHelper.OpenFolder(_tvShowListViewModel.SelectedTVShow!.FolderPath!);

        private void OpenSeason(object sender, RoutedEventArgs e) =>
            ExplorerHelper.OpenFolder(_tvShowListViewModel.SelectedSeason!.FolderPath!);

        private void OpenSeasonMetadata(object sender, RoutedEventArgs e) =>
            ExplorerHelper.OpenFolder(_tvShowListViewModel.SelectedSeason!.MetadataFolderPath!);

        private void OpenEpisode(object sender, RoutedEventArgs e) =>
            ExplorerHelper.OpenFolderAndSelectFile(_tvShowListViewModel.SelectedEpisode!.FilePath!);

        private void OpenEpisodeXMLMetadata(object sender, RoutedEventArgs e) =>
            ExplorerHelper.OpenFolderAndSelectFile(_tvShowListViewModel.SelectedEpisode!.XMLFile!);

        private void OpenMovie(object sender, RoutedEventArgs e) =>
            ExplorerHelper.OpenFolder(_movieListViewModel.SelectedMovie!.FolderPath!);

        private void OpenMovieFile(object sender, RoutedEventArgs e) =>
            ExplorerHelper.OpenFolderAndSelectFile(_movieListViewModel.SelectedMovieFile!.FilePath!);

        // Overrides are bound to the matched ID, so a title with no ID yet (never fetched) can't have any.
        private void TVNamingOverrides(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_tvShowListViewModel.SelectedTVShow?.ID) || string.IsNullOrEmpty(_tvShowListViewModel.SelectedTVShow.FolderPath))
            {
                AppMessageBox.Show(this, "Fetch or Process this show first so it is matched to a series, then set its naming overrides.", MessageCaptions.MatchRequired, MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            new TitleOverridesDialog(_tvShowListViewModel.SelectedTVShow.Name ?? _tvShowListViewModel.SelectedTVShow.FolderPath, _tvShowListViewModel.SelectedTVShow.FolderPath, _tvShowListViewModel.SelectedTVShow.ID, isTv: true, NamingPreviewSample.FromTVShow(_tvShowListViewModel.SelectedTVShow)) { Owner = this }.ShowDialog();
            _tvShowListViewModel.SelectedTVShow.RefreshOverrideStatus();
        }

        #region Clear Naming Overrides

        // Every clear is confirmed (the sidecar goes to the Recycle Bin, but the question keeps a stray
        // menu click from silently dropping a title's formats). Only titles that actually have a sidecar
        // (active or ignored) are counted and touched.
        private static bool HasOverrides(TitleOverridesStore.Status status) => status != TitleOverridesStore.Status.None;

        private void ClearTVNamingOverrides(object sender, RoutedEventArgs e) =>
            ClearTVOverrides([_tvShowListViewModel.SelectedTVShow!], $"Remove the naming overrides for \"{_tvShowListViewModel.SelectedTVShow!.Name ?? _tvShowListViewModel.SelectedTVShow.FolderName}\"?");

        private void ClearSelectedTVNamingOverrides(object sender, RoutedEventArgs e) =>
            ClearTVOverrides(BuildSelectedShowList(), "Remove the naming overrides for the selected TV shows?");

        private void ToolsClearTVOverrides(object sender, RoutedEventArgs e) =>
            ClearTVOverrides(_tvShowObservableCollection, "Remove the naming overrides for all TV shows?");

        private void ClearMovieNamingOverrides(object sender, RoutedEventArgs e) =>
            ClearMovieOverrides([_movieListViewModel.SelectedMovie!], $"Remove the naming overrides for \"{_movieListViewModel.SelectedMovie!.Name ?? _movieListViewModel.SelectedMovie.FolderName}\"?");

        private void ClearSelectedMovieNamingOverrides(object sender, RoutedEventArgs e) =>
            ClearMovieOverrides(BuildSelectedMovieList(), "Remove the naming overrides for the selected movies?");

        private void ToolsClearMovieOverrides(object sender, RoutedEventArgs e) =>
            ClearMovieOverrides(_movieObservableCollection, "Remove the naming overrides for all movies?");

        private void ClearTVOverrides(IEnumerable<TVShow> shows, string question) =>
            ClearOverrides([.. shows.Where(s => HasOverrides(s.OverrideStatus)).Select(s => (s.FolderPath, s.OverrideStatus, (Action)s.RefreshOverrideStatus))], question, "TV Shows", "TV show");

        private void ClearMovieOverrides(IEnumerable<Movie> movies, string question) =>
            ClearOverrides([.. movies.Where(m => HasOverrides(m.OverrideStatus)).Select(m => (m.FolderPath, m.OverrideStatus, (Action)m.RefreshOverrideStatus))], question, "Movies", "movie");

        private void ClearOverrides(List<(string? FolderPath, TitleOverridesStore.Status Status, Action Refresh)> titles, string question, string caption, string noun)
        {
            if (titles.Count == 0)
            {
                AppMessageBox.Show(this, $"None of these {caption.ToLowerInvariant()} have naming overrides.", MessageCaptions.ClearNamingOverrides, MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            int ignored = titles.Count(t => t.Status == TitleOverridesStore.Status.InactiveDifferentMatch);
            string detail = ignored > 0 ? $"{titles.Count} with overrides ({titles.Count - ignored} active, {ignored} ignored)" : $"{titles.Count} with overrides";
            string message = $"{question}{Environment.NewLine}{Environment.NewLine}{detail}. Folders and files that are already renamed stay as they are; the next Process uses your global formats. The override files go to the Recycle Bin.";
            if (AppMessageBox.Show(this, message, MessageCaptions.ClearNamingOverrides, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
            {
                return;
            }

            int cleared = 0;
            foreach ((string? folderPath, _, Action refresh) in titles)
            {
                try
                {
                    if (!string.IsNullOrEmpty(folderPath) && TitleOverridesStore.Clear(folderPath))
                    {
                        cleared++;
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Message($"Could not clear naming overrides in \"{folderPath}\": {ex.Message}", MediaScoutMessage.MessageType.TaskError, Models.TranscriptContext.None);
                }

                refresh();
            }

            Message($"Cleared naming overrides: {cleared} {noun}{(cleared == 1 ? string.Empty : "s")}", MediaScoutMessage.MessageType.TaskResult, Models.TranscriptContext.None);
        }

        #endregion

        private void MovieNamingOverrides(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_movieListViewModel.SelectedMovie?.ID) || string.IsNullOrEmpty(_movieListViewModel.SelectedMovie.FolderPath))
            {
                AppMessageBox.Show(this, "Fetch or Process this movie first so it is matched to a title, then set its naming overrides.", MessageCaptions.MatchRequired, MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            new TitleOverridesDialog(_movieListViewModel.SelectedMovie.Name ?? _movieListViewModel.SelectedMovie.FolderPath, _movieListViewModel.SelectedMovie.FolderPath, _movieListViewModel.SelectedMovie.ID, isTv: false, NamingPreviewSample.FromMovie(_movieListViewModel.SelectedMovie)) { Owner = this }.ShowDialog();
            _movieListViewModel.SelectedMovie.RefreshOverrideStatus();
        }

        private void OpenActorThumb(object sender, RoutedEventArgs e)
        {
            if (!Properties.Settings.Default.SaveXBMCMeta)
            {
                return;
            }

            ExplorerHelper.OpenFolderAndSelectFile(Path.Combine(_selectedPerson!.XBMCFolderPath!, _selectedPerson.XBMCFileName!));
        }

        #endregion

        #region TV Series, Season, Episode And Movie Listbox Routines

        #region TV Shows ListBox Routines

        private void TVShowsSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ListBox list = tvShowListPanel.ListPanel.ItemsListView;
            if (list.SelectedItems.Count > 1)
            {
                list.ItemTemplate = FindResource("MultipleTVShowsTemplate") as DataTemplate;
                return;
            }

            if (list.SelectedIndex == -1)
            {
                _tvShowListViewModel.SelectedTVShow = null;
                _tvShowListViewModel.CurrentView = TVShowDetailView.List;
                ShowNoTVShowImages();
                return;
            }

            TVShow show = (TVShow)list.SelectedItem;
            (_tvShowListViewModel.SelectedTVShow, _tvShowListViewModel.SelectedTVShowIndex) = (show, list.SelectedIndex);
            if (show.IsUnsortedEpisodeCollection)
            {
                list.ItemTemplate = FindResource("UnsortedEpisodesCollectionTemplate") as DataTemplate;
                OpenUnsortedEpisodes();
                return;
            }

            list.ItemTemplate = FindResource("TVShowsTemplate") as DataTemplate;
            OpenTVShowDetail();
            show.Load();
            UpdateTVPoster(show, TVShowPosterType.Poster);
            UpdateTVPoster(show, TVShowPosterType.Backdrop);
            UpdateTVPoster(show, TVShowPosterType.Banner);
        }

        private void OpenTVShowDetail()
        {
            _tvShowListViewModel.CurrentView = TVShowDetailView.Detail;
            FocusTVShowTile();
        }

        // The gallery tiles report plain mouse presses, so a double click is a press that is the second of a pair.
        private static bool IsDoubleClick(MouseButtonEventArgs e) => e.ClickCount == 2;

        private void TVShowTilePressed(object sender, MouseButtonEventArgs e)
        {
            if (IsDoubleClick(e))
            {
                OpenSeasons();
            }
        }

        private void ViewSeasons(object sender, RoutedEventArgs e) =>
            OpenSeasons();

        private void OpenUnsortedEpisodes()
        {
            _tvShowListViewModel.SelectedSeason = _tvShowListViewModel.SelectedTVShow!.UnsortedEpisodeCollection![0].Season;
            OpenEpisodes();
        }

        private void OpenSeasons()
        {
            if (!_tvShowListViewModel.SelectedTVShow!.IsUnsortedEpisodeCollection)
            {
                OpenSeasonGallery();
            }
            else if (tvShowListPanel.TVShowEpisodesPanel.Visibility == Visibility.Visible)
            {
                OpenTVShowDetail();
            }
            else
            {
                OpenUnsortedEpisodes();
            }
        }

        private void OpenSeasonGallery()
        {
            _tvShowListViewModel.CurrentView = TVShowDetailView.Seasons;
            tvShowListPanel.TVShowSeasonsPanel.DataContext = _tvShowListViewModel.SelectedTVShow;

            FocusSeasonTile();
        }

        #endregion

        #region Seasons ListBox Routines

        private void SeasonsSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ListBox list = tvShowListPanel.TVShowSeasonsPanel.SeasonsListBox;
            int selectedCount = list.SelectedItems.Count;
            list.ItemTemplate = FindResource(GetSeasonsTemplateKey(selectedCount)) as DataTemplate;
            if (selectedCount > 1 || list.SelectedIndex == -1)
            {
                return;
            }

            _tvShowListViewModel.SelectedSeason = (Season)list.SelectedItem;
            _tvShowListViewModel.SelectedSeasonIndex = list.SelectedIndex;
            UpdateSeasonPoster(_tvShowListViewModel.SelectedSeason, TVShowPosterType.SeasonPoster);
            UpdateSeasonPoster(_tvShowListViewModel.SelectedSeason, TVShowPosterType.SeasonBackdrop);
            UpdateSeasonPoster(_tvShowListViewModel.SelectedSeason, TVShowPosterType.SeasonBanner);
            _tvShowListViewModel.SelectedSeason.RefreshEpisodeAggregates();
        }

        private void SeasonTilePressed(object sender, MouseButtonEventArgs e)
        {
            if (IsDoubleClick(e))
            {
                OpenEpisodes();
            }
        }

        // Details-view counterpart to SeasonTilePressed above - MouseDoubleClick (unlike the
        // gallery tile's plain MouseDown) already only fires on an actual double-click, so there's no
        // ClickCount check needed here.
        private void SeasonsDetailsRow_DoubleClick(object sender, MouseButtonEventArgs e) =>
            OpenEpisodes();

        private void ViewEpisodes(object sender, RoutedEventArgs e) =>
            OpenEpisodes();

        private void OpenEpisodes()
        {
            // An unsorted show has no season level above its episodes to go back to.
            tvShowListPanel.TVShowEpisodesPanel.BackButton.Visibility = _tvShowListViewModel.SelectedSeason!.TVShow!.IsUnsortedEpisodeCollection ? Visibility.Collapsed : Visibility.Visible;
            _tvShowListViewModel.CurrentView = TVShowDetailView.Episodes;
            tvShowListPanel.TVShowEpisodesPanel.DataContext = _tvShowListViewModel.SelectedSeason;

            FocusEpisodeTile();
        }

        private void SeasonBack(object sender, RoutedEventArgs e) =>
            OpenTVShowDetail();

        #endregion

        #region Episodes ListBox Routines

        private void EpisodesSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ListBox list = tvShowListPanel.TVShowEpisodesPanel.EpisodesListBox;
            int selectedCount = list.SelectedItems.Count;
            list.ItemTemplate = FindResource(GetEpisodesTemplateKey(selectedCount)) as DataTemplate;
            if (selectedCount > 1 || list.SelectedIndex == -1)
            {
                return;
            }

            _tvShowListViewModel.SelectedEpisode = list.SelectedItem as Episode;
            _tvShowListViewModel.SelectedEpisodeIndex = list.SelectedIndex;
            _tvShowListViewModel.SelectedEpisode!.Load();

            UpdateEpisodePoster(_tvShowListViewModel.SelectedEpisode, _tvShowListViewModel.SelectedEpisode.PosterFilename);
        }

        private void EpisodesBack(object sender, RoutedEventArgs e) =>
            OpenSeasons();

        #endregion

        #region Movies ListBox Routines

        private void MoviesSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ListBox list = movieListPanel.ListPanel.ItemsListView;
            if (list.SelectedItems.Count > 1)
            {
                list.ItemTemplate = FindResource("MultipleMoviesTemplate") as DataTemplate;
                return;
            }

            list.ItemTemplate = FindResource("MoviesTemplate") as DataTemplate;
            if (list.SelectedIndex == -1)
            {
                _movieListViewModel.SelectedMovie = null;
                _movieListViewModel.CurrentView = MovieDetailView.List;
                ShowNoMovieImages();
                return;
            }

            Movie movie = (Movie)list.SelectedItem;
            (_movieListViewModel.SelectedMovie, _movieListViewModel.SelectedMovieIndex) = (movie, list.SelectedIndex);
            if (movie.IsUnsortedFileCollection)
            {
                list.ItemTemplate = FindResource("UnsortedFilesCollectionTemplate") as DataTemplate;
                OpenMovieFiles();
                return;
            }

            OpenMovieDetail();
            movie.Load();
            UpdateMoviePoster(movie, MoviePosterType.Poster);
            UpdateMoviePoster(movie, MoviePosterType.Backdrop);
        }

        private void OpenMovieDetail()
        {
            _movieListViewModel.CurrentView = MovieDetailView.Detail;
            FocusMovieTile();
        }

        private void MovieTilePressed(object sender, MouseButtonEventArgs e)
        {
            if (IsDoubleClick(e))
            {
                OpenMovieFiles();
            }
        }

        private void OpenMovieFiles()
        {
            // An unsorted movie folder has no movie level above its files to go back to.
            movieListPanel.MovieFilePanel.BackButton.Visibility = _movieListViewModel.SelectedMovie!.IsUnsortedFileCollection ? Visibility.Collapsed : Visibility.Visible;
            _movieListViewModel.CurrentView = MovieDetailView.FileGallery;
            movieListPanel.MovieFilePanel.DataContext = _movieListViewModel.SelectedMovie;
            FocusMovieFileTile();
        }

        #endregion

        #region Movie File ListBox Routines

        private void MovieFilesSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ListBox list = movieListPanel.MovieFilePanel.MovieFilesListBox;
            int selectedCount = list.SelectedItems.Count;
            list.ItemTemplate = FindResource(GetMovieFilesTemplateKey(selectedCount)) as DataTemplate;
            if (selectedCount > 1 || list.SelectedIndex == -1)
            {
                return;
            }

            _movieListViewModel.SelectedMovieFile = (MovieFile)list.SelectedItem;
            _movieListViewModel.SelectedMovieFileIndex = list.SelectedIndex;
            UpdateMovieFilePoster(_movieListViewModel.SelectedMovieFile, MoviePosterType.FilePoster);
            UpdateMovieFilePoster(_movieListViewModel.SelectedMovieFile, MoviePosterType.FileBackdrop);
        }

        private void MovieFileBack(object sender, RoutedEventArgs e) =>
            OpenMovieDetail();

        #endregion

        #region Actor Listbox Routines

        // Actor/Crew rows aren't selected first and then acted on - the Fetch/Change/Remove/Open
        // context menu (ActorsMenu) is triggered by right-clicking a row directly, so read the
        // target Person straight off that row's DataContext rather than any list's SelectedItem.
        private void ActorRow_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e) =>
            _selectedPerson = (sender as FrameworkElement)?.DataContext as Person;

        #endregion

        #endregion

        #region  Build Selected Items List

        private ObservableCollection<TVShow> BuildSelectedShowList()
        {
            return [.. tvShowListPanel.ListPanel.ItemsListView.SelectedItems.Cast<TVShow>()];
        }

        // The gallery ListBox and the Details DataGrid of a panel each keep their own selection (only the
        // current item is shared), so the selected rows come from whichever of the two is showing.
        private static IList SelectedItemsOf(ListBox galleryList, DataGrid detailsGrid) =>
            detailsGrid.Visibility == Visibility.Visible ? detailsGrid.SelectedItems : galleryList.SelectedItems;

        // A Details grid has one right-click menu for any selection, so its Process / Strip / Fetch items call
        // this: more than one selected row runs the multiple-selection action (as the gallery's menu does),
        // otherwise the single-item one.
        private static void RouteBySelection(DataGrid grid, RoutedEventHandler single, RoutedEventHandler multiple, object sender, RoutedEventArgs e) =>
            (grid.SelectedItems.Count > 1 ? multiple : single)(sender, e);

        private void ProcessSeasonsDetails(object sender, RoutedEventArgs e) =>
            RouteBySelection(tvShowListPanel.TVShowSeasonsPanel.SeasonsDetailsGrid, ProcessSelectedSeason, ProcessSelectedSeasons, sender, e);

        private void StripSeasonsDetails(object sender, RoutedEventArgs e) =>
            RouteBySelection(tvShowListPanel.TVShowSeasonsPanel.SeasonsDetailsGrid, StripSelectedSeason, StripSelectedSeasons, sender, e);

        private void FetchEpisodesDetails(object sender, RoutedEventArgs e) =>
            RouteBySelection(tvShowListPanel.TVShowEpisodesPanel.EpisodesDetailsGrid, FetchSelectedEpisode, FetchSelectedEpisodes, sender, e);

        private void ProcessEpisodesDetails(object sender, RoutedEventArgs e) =>
            RouteBySelection(tvShowListPanel.TVShowEpisodesPanel.EpisodesDetailsGrid, ProcessSelectedEpisode, ProcessSelectedEpisodes, sender, e);

        private void StripEpisodesDetails(object sender, RoutedEventArgs e) =>
            RouteBySelection(tvShowListPanel.TVShowEpisodesPanel.EpisodesDetailsGrid, StripSelectedEpisode, StripSelectedEpisodes, sender, e);

        private void ProcessMovieFilesDetails(object sender, RoutedEventArgs e) =>
            RouteBySelection(movieListPanel.MovieFilePanel.MovieFilesDetailsGrid, ProcessSelectedMovieFile, ProcessSelectedMovieFiles, sender, e);

        private void StripMovieFilesDetails(object sender, RoutedEventArgs e) =>
            RouteBySelection(movieListPanel.MovieFilePanel.MovieFilesDetailsGrid, StripSelectedMovieFile, StripSelectedMovieFiles, sender, e);

        private ObservableCollection<Season> BuildSelectedSeasonList()
        {
            return [.. SelectedItemsOf(tvShowListPanel.TVShowSeasonsPanel.SeasonsListBox, tvShowListPanel.TVShowSeasonsPanel.SeasonsDetailsGrid).Cast<Season>()];
        }

        private ObservableCollection<Episode> BuildSelectedEpisodeList()
        {
            return [.. SelectedItemsOf(tvShowListPanel.TVShowEpisodesPanel.EpisodesListBox, tvShowListPanel.TVShowEpisodesPanel.EpisodesDetailsGrid).Cast<Episode>()];
        }

        private ObservableCollection<Movie> BuildSelectedMovieList()
        {
            return [.. movieListPanel.ListPanel.ItemsListView.SelectedItems.Cast<Movie>()];
        }

        private ObservableCollection<MovieFile> BuildSelectedMovieFileList()
        {
            return [.. SelectedItemsOf(movieListPanel.MovieFilePanel.MovieFilesListBox, movieListPanel.MovieFilePanel.MovieFilesDetailsGrid).Cast<MovieFile>()];
        }

        #endregion

        #region  Fetch List Items(TV Series, Movie And Episode) Routines

        #region  Fetch TV

        private async void FetchSelectedTV(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.FetchSelectedTVCommand.ExecuteAsync(_tvShowListViewModel.SelectedTVShow);

        private async void FetchSelectedTVs(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.FetchMultipleTVCommand.ExecuteAsync((BuildSelectedShowList(), false));

        private async void FetchAllTVShows(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.FetchMultipleTVCommand.ExecuteAsync((new ObservableCollection<TVShow>(_tvShowObservableCollection), true));

        #endregion

        #region  Fetch Movie

        private async void FetchSelectedMovie(object sender, RoutedEventArgs e) =>
            await _movieListViewModel.FetchSelectedMovieCommand.ExecuteAsync(_movieListViewModel.SelectedMovie);

        private async void FetchSelectedMovies(object sender, RoutedEventArgs e) =>
            await _movieListViewModel.FetchMultipleMoviesCommand.ExecuteAsync((BuildSelectedMovieList(), false));

        private async void FetchAllMovies(object sender, RoutedEventArgs e) =>
            await _movieListViewModel.FetchMultipleMoviesCommand.ExecuteAsync((new ObservableCollection<Movie>(_movieObservableCollection), true));

        #endregion

        #region  Fetch Episode

        private async void FetchSelectedEpisode(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.FetchSelectedEpisodeCommand.ExecuteAsync(_tvShowListViewModel.SelectedEpisode);

        private async void FetchSelectedEpisodes(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.FetchMultipleEpisodesCommand.ExecuteAsync(BuildSelectedEpisodeList());

        #endregion

        #region Fetch Actor

        private async void FetchSelectedActorThumb(object sender, RoutedEventArgs e) =>
            await (_selectedPerson!.IsMovieActor
                ? _movieListViewModel.FetchSelectedActorThumbCommand.ExecuteAsync(_selectedPerson)
                : _tvShowListViewModel.FetchSelectedActorThumbCommand.ExecuteAsync(_selectedPerson));

        #endregion

        #endregion

        #region Strip Routines

        // Holding Ctrl while choosing Strip asks for a Deep Strip. The view models ask the question and run the strip.
        private static bool DeepStripRequested => Keyboard.Modifiers.HasFlag(ModifierKeys.Control);

        private async void StripSelectedTV(object? sender, RoutedEventArgs? e) =>
            await _tvShowListViewModel.ConfirmAndStripTVShowAsync(_tvShowListViewModel.SelectedTVShow!, DeepStripRequested);

        private async void StripSelectedTVs(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.ConfirmAndStripTVShowsAsync(BuildSelectedShowList(), DeepStripRequested, false);

        private async void StripAllTVShows(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.ConfirmAndStripTVShowsAsync([.. _tvShowObservableCollection], DeepStripRequested, true);

        private async void StripSelectedSeason(object? sender, RoutedEventArgs? e) =>
            await _tvShowListViewModel.ConfirmAndStripSeasonAsync(_tvShowListViewModel.SelectedSeason!, DeepStripRequested);

        private async void StripSelectedSeasons(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.ConfirmAndStripSeasonsAsync(_tvShowListViewModel.SelectedTVShow!, BuildSelectedSeasonList(), DeepStripRequested, false);

        private async void StripAllSeasons(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.ConfirmAndStripSeasonsAsync(_tvShowListViewModel.SelectedTVShow!, _tvShowListViewModel.SelectedTVShow!.SeasonCollection!, DeepStripRequested, true);

        private async void StripSelectedEpisode(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.ConfirmAndStripEpisodeAsync(_tvShowListViewModel.SelectedEpisode!);

        private async void StripSelectedEpisodes(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.ConfirmAndStripEpisodesAsync(_tvShowListViewModel.SelectedSeason!, BuildSelectedEpisodeList(), false);

        private async void StripAllEpisodes(object sender, RoutedEventArgs e)
        {
            if (_tvShowListViewModel.SelectedSeason is { } season)
            {
                await _tvShowListViewModel.ConfirmAndStripEpisodesAsync(season, season.EpisodeCollection!, true);
            }
        }

        private async void StripSelectedMovie(object? sender, RoutedEventArgs? e) =>
            await _movieListViewModel.ConfirmAndStripMovieAsync(_movieListViewModel.SelectedMovie!, DeepStripRequested);

        private async void StripSelectedMovies(object sender, RoutedEventArgs e) =>
            await _movieListViewModel.ConfirmAndStripMoviesAsync(BuildSelectedMovieList(), DeepStripRequested, false);

        private async void StripAllMovies(object sender, RoutedEventArgs e) =>
            await _movieListViewModel.ConfirmAndStripMoviesAsync([.. _movieObservableCollection], DeepStripRequested, true);

        private async void StripSelectedMovieFile(object? sender, RoutedEventArgs? e) =>
            await _movieListViewModel.ConfirmAndStripMovieFileAsync(_movieListViewModel.SelectedMovieFile!);

        private async void StripSelectedMovieFiles(object sender, RoutedEventArgs e) =>
            await _movieListViewModel.ConfirmAndStripMovieFilesAsync(_movieListViewModel.SelectedMovie!, BuildSelectedMovieFileList(), false);

        private async void StripAllMovieFiles(object sender, RoutedEventArgs e)
        {
            if (_movieListViewModel.SelectedMovie is { } movie)
            {
                await _movieListViewModel.ConfirmAndStripMovieFilesAsync(movie, movie.MovieFileCollection!, true);
            }
        }

        #endregion

        #region Strip Actor Routines

        private void StripSelectedActorThumb(object sender, RoutedEventArgs e)
        {
            Person person = _selectedPerson!;
            string msg = $"Are you sure you want to delete images for this actor (\"{person.Name}\")?";
            if (AppMessageBox.Show(msg, MessageCaptions.Strip, MessageBoxButton.YesNo, MessageBoxImage.Exclamation, MessageBoxResult.No) == MessageBoxResult.Yes)
            {
                if (person.IsMovieActor) _movieListViewModel.StripSelectedActorThumbCommand.Execute(person);
                else _tvShowListViewModel.StripSelectedActorThumbCommand.Execute(person);
                Message("Done", MediaScoutMessage.MessageType.Task, Models.TranscriptContext.None);
            }
        }

        #endregion

        #region Processing (TV, Seasons, Episode, Movie and Movie File) Routines

        #region Process TV Routines

        private async void ProcessSelectedTV(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.ProcessSelectedTVCommand.ExecuteAsync(_tvShowListViewModel.SelectedTVShow);

        private async void ProcessSelectedTVs(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.ProcessMultipleTVCommand.ExecuteAsync((BuildSelectedShowList(), false));

        private async void ProcessAllTVShows(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.ProcessMultipleTVCommand.ExecuteAsync((new ObservableCollection<TVShow>(_tvShowObservableCollection), true));

        #endregion

        #region Process Season Routines

        private async void ProcessSelectedSeason(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.ProcessSelectedSeasonCommand.ExecuteAsync(_tvShowListViewModel.SelectedSeason);

        private async void ProcessSelectedSeasons(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.ProcessMultipleSeasonsCommand.ExecuteAsync((BuildSelectedSeasonList(), false));

        private async void ProcessAllSeasons(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.ProcessMultipleSeasonsCommand.ExecuteAsync((_tvShowListViewModel.SelectedTVShow!.SeasonCollection!, true));

        #endregion

        #region Process Episode Routines

        private async void ProcessSelectedEpisode(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.ProcessSelectedEpisodeCommand.ExecuteAsync(_tvShowListViewModel.SelectedEpisode);

        private async void ProcessSelectedEpisodes(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.ProcessMultipleEpisodesCommand.ExecuteAsync((BuildSelectedEpisodeList(), false));

        private async void ProcessAllEpisodes(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.ProcessMultipleEpisodesCommand.ExecuteAsync((_tvShowListViewModel.SelectedSeason!.EpisodeCollection!, true));

        #endregion

        #region Process Movie Routines

        private async void ProcessSelectedMovie(object sender, RoutedEventArgs e) =>
            await _movieListViewModel.ProcessSelectedMovieCommand.ExecuteAsync(_movieListViewModel.SelectedMovie);

        private async void ProcessSelectedMovies(object sender, RoutedEventArgs e) =>
            await _movieListViewModel.ProcessMultipleMoviesCommand.ExecuteAsync(BuildSelectedMovieList());

        private void WhileHidden(Action action)
        {
            Visibility = Visibility.Hidden;
            try
            {
                action();
            }
            finally
            {
                Show();
            }
        }

        private async void ProcessAllMovies(object sender, RoutedEventArgs e)
        {
            ProcessAllMoviesDialog dialog = _dialogFactories.ProcessAllMoviesDialogFactory.Create(_movieObservableCollection, LanguageHelper.GetLanguageAbbreviation());
            dialog.Owner = this;

            // The window steps aside while the dialog looks for a match for every movie.
            WhileHidden(() => dialog.ShowDialog());

            if (dialog.DialogResult != true)
            {
                return;
            }

            await _movieListViewModel.ProcessAllMoviesFromDialogCommand.ExecuteAsync(dialog.MovieSearchList);
        }

        #endregion

        #region Process Movie File Routines

        private async void ProcessSelectedMovieFile(object sender, RoutedEventArgs e) =>
            await _movieListViewModel.ProcessSelectedMovieFileCommand.ExecuteAsync(_movieListViewModel.SelectedMovieFile);

        private async void ProcessSelectedMovieFiles(object sender, RoutedEventArgs e) =>
            await _movieListViewModel.ProcessMultipleMovieFilesCommand.ExecuteAsync((BuildSelectedMovieFileList(), false));

        private async void ProcessAllMovieFiles(object sender, RoutedEventArgs e) =>
            await _movieListViewModel.ProcessMultipleMovieFilesCommand.ExecuteAsync((_movieListViewModel.SelectedMovie!.MovieFileCollection!, true));

        #endregion

        #endregion

        #region Transcript Tab Functions

        public void TVScout_Message(string text, MediaScoutMessage.MessageType messageType, Models.TranscriptContext? context)
        {
            // The message an aborted operation leaves behind says nothing the user needs.
            if (text == "Thread was being aborted.")
            {
                return;
            }

            _transcriptViewModel.AddMessage(text, messageType, context);

            // Strip (and any other purely-synchronous, no-await operation) writes many of
            // these messages back-to-back on the UI thread with no real await in between, so
            // WPF never gets a chance to actually render them until the whole operation
            // returns - the transcript otherwise appears to sit still and then dump everything
            // at once. Pumping the dispatcher up to (but not including) Input priority here
            // forces any pending Render-priority layout/paint work for the text just added to
            // run immediately, so each line appears as it's written. Async operations that
            // already await real work are unaffected other than this harmless extra pump.
            Dispatcher.Invoke(DispatcherPriority.Background, new Action(() => { }));

            _logger.Log(LogLevelFor(messageType), "{Text}", text);
        }

        private static LogLevel LogLevelFor(MediaScoutMessage.MessageType messageType) => messageType switch
        {
            MediaScoutMessage.MessageType.TaskError => LogLevel.Error,
            MediaScoutMessage.MessageType.Error => LogLevel.Error,
            MediaScoutMessage.MessageType.FatalError => LogLevel.Critical,
            MediaScoutMessage.MessageType.Warning => LogLevel.Warning,
            MediaScoutMessage.MessageType.TaskWarning => LogLevel.Warning,
            MediaScoutMessage.MessageType.Interruption => LogLevel.Warning,
            _ => LogLevel.Information,
        };

        #endregion

        #region Images Functions

        #region TV Series Image Functions

        #region Managed Image Display Routines

        // Runs on the window's own thread: pictures are set from the operation threads too.
        private void RunOnUiThread(DispatcherPriority priority, Action action)
        {
            if (Dispatcher.CheckAccess())
            {
                action();
            }
            else
            {
                Dispatcher.Invoke(priority, action);
            }
        }

        private void UpdateTVPoster(TVShow? tvShow, TVShowPosterType tvShowPosterType) => RunOnUiThread(DispatcherPriority.Normal, () =>
        {
            ImageUserControl? picture = tvShowPosterType switch
            {
                TVShowPosterType.Poster => tvShowListPanel.TVShowDetailPanel.TVPosterImage,
                TVShowPosterType.Backdrop => tvShowListPanel.TVShowDetailPanel.TVBackdropImage,
                TVShowPosterType.Banner => tvShowListPanel.TVShowDetailPanel.TVBannerImage,
                _ => null,
            };

            if (picture != null)
            {
                picture.SourcePath = tvShow?.ResolveImagePath(tvShowPosterType);
            }
        });

        private void UpdateSeasonPoster(Season? season, TVShowPosterType tvShowPosterType) => RunOnUiThread(DispatcherPriority.Normal, () =>
        {
            ImageUserControl? picture = tvShowPosterType switch
            {
                TVShowPosterType.SeasonPoster => tvShowListPanel.TVShowSeasonsPanel.SeasonPosterImage,
                TVShowPosterType.SeasonBackdrop => tvShowListPanel.TVShowSeasonsPanel.SeasonBackdropImage,
                TVShowPosterType.SeasonBanner => tvShowListPanel.TVShowSeasonsPanel.SeasonBannerImage,
                _ => null,
            };

            if (picture != null)
            {
                picture.SourcePath = season?.ResolveImagePath(tvShowPosterType);
                if (tvShowPosterType == TVShowPosterType.SeasonPoster)
                {
                    season?.RefreshTilePosterPath();
                }
            }
        });

        private void UpdateEpisodePoster(Episode episode, string? fileName) => RunOnUiThread(DispatcherPriority.Normal, () =>
        {
            tvShowListPanel.TVShowEpisodesPanel.EpisodePosterImage.SourcePath = episode?.ResolveImagePath(fileName);
            episode?.RefreshTilePosterPath();
        });

        #endregion

        #region TV And Season Poster Functions

        private async void ChangeSelectedTVPoster(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.ChangeSelectedTVPosterCommand.ExecuteAsync(_tvShowListViewModel.SelectedTVShow);

        private async void ChangeSelectedSeasonPoster(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.ChangeSelectedSeasonPosterCommand.ExecuteAsync(_tvShowListViewModel.SelectedSeason);

        private void RemoveSelectedTVPoster(object sender, RoutedEventArgs e) =>
            _tvShowListViewModel.RemoveSelectedTVPosterCommand.Execute(_tvShowListViewModel.SelectedTVShow);

        private void RemoveSelectedSeasonPoster(object sender, RoutedEventArgs e) =>
            _tvShowListViewModel.RemoveSelectedSeasonPosterCommand.Execute(_tvShowListViewModel.SelectedSeason);

        #endregion

        #region TV And Season Backdrop Functions

        private async void ChangeSelectedTVBackdrop(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.ChangeSelectedTVBackdropCommand.ExecuteAsync(_tvShowListViewModel.SelectedTVShow);

        private async void ChangeSelectedSeasonBackdrop(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.ChangeSelectedSeasonBackdropCommand.ExecuteAsync(_tvShowListViewModel.SelectedSeason);

        private void RemoveSelectedTVBackdrop(object sender, RoutedEventArgs e) =>
            _tvShowListViewModel.RemoveSelectedTVBackdropCommand.Execute(_tvShowListViewModel.SelectedTVShow);

        private void RemoveSelectedSeasonBackdrop(object sender, RoutedEventArgs e) =>
            _tvShowListViewModel.RemoveSelectedSeasonBackdropCommand.Execute(_tvShowListViewModel.SelectedSeason);

        #endregion

        #region TV And Season Banner Functions

        private async void ChangeSelectedTVBanner(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.ChangeSelectedTVBannerCommand.ExecuteAsync(_tvShowListViewModel.SelectedTVShow);

        private async void ChangeSelectedSeasonBanner(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.ChangeSelectedSeasonBannerCommand.ExecuteAsync(_tvShowListViewModel.SelectedSeason);

        private void RemoveSelectedTVBanner(object sender, RoutedEventArgs e) =>
            _tvShowListViewModel.RemoveSelectedTVBannerCommand.Execute(_tvShowListViewModel.SelectedTVShow);

        private void RemoveSelectedSeasonBanner(object sender, RoutedEventArgs e) =>
            _tvShowListViewModel.RemoveSelectedSeasonBannerCommand.Execute(_tvShowListViewModel.SelectedSeason);

        #endregion

        #region Episode Poster Functions

        private async void ChangeEpisodePosterFromFile(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.ChangeEpisodePosterFromFileCommand.ExecuteAsync(_tvShowListViewModel.SelectedEpisode);

        private void RemoveSelectedEpisodePoster(object sender, RoutedEventArgs e) =>
            _tvShowListViewModel.RemoveSelectedEpisodePosterCommand.Execute(_tvShowListViewModel.SelectedEpisode);

        private void ManageEpisodeSubtitles(object sender, RoutedEventArgs e) =>
            _tvShowListViewModel.ManageEpisodeSubtitlesCommand.Execute(_tvShowListViewModel.SelectedEpisode);

        private async void ChangeEpisodeSubtitle(object sender, RoutedEventArgs e) =>
            await _tvShowListViewModel.ChangeEpisodeSubtitleCommand.ExecuteAsync(_tvShowListViewModel.SelectedEpisode);

        #endregion

        #endregion

        #region Movie Image Functions

        #region Managed Image Display Routines

        private void UpdateMoviePoster(Movie? movie, MoviePosterType moviePosterType) => RunOnUiThread(DispatcherPriority.Send, () =>
        {
            ImageUserControl? picture = moviePosterType switch
            {
                MoviePosterType.Poster => movieListPanel.MovieDetailPanel.MoviePosterImage,
                MoviePosterType.Backdrop => movieListPanel.MovieDetailPanel.MovieBackdropImage,
                _ => null,
            };

            if (picture != null)
            {
                picture.SourcePath = movie?.ResolveImagePath(moviePosterType);
            }
        });

        private void UpdateMovieFilePoster(MovieFile? movieFile, MoviePosterType moviePosterType) => RunOnUiThread(DispatcherPriority.Send, () =>
        {
            ImageUserControl? picture = moviePosterType switch
            {
                MoviePosterType.FilePoster => movieListPanel.MovieFilePanel.MovieFilePosterImage,
                MoviePosterType.FileBackdrop => movieListPanel.MovieFilePanel.MovieFileBackdropImage,
                _ => null,
            };

            if (picture != null)
            {
                picture.SourcePath = movieFile?.ResolveImagePath(moviePosterType);
                if (moviePosterType == MoviePosterType.FilePoster)
                {
                    movieFile?.RefreshTilePosterPath();
                }
            }
        });

        private void RefreshSelectedItemExternalSubtitles() => RunOnUiThread(DispatcherPriority.Send, () =>
        {
            _movieListViewModel.SelectedMovieFile?.Movie?.RefreshExternalSubtitlesDisplay();
            _movieListViewModel.SelectedMovie?.RefreshExternalSubtitlesDisplay();
            _tvShowListViewModel.SelectedEpisode?.RefreshExternalSubtitlesDisplay();
        });

        private void RemoveMovieFilePoster(object sender, RoutedEventArgs e) =>
            _movieListViewModel.RemoveMovieFilePosterCommand.Execute(_movieListViewModel.SelectedMovieFile);

        private async void ChangeMovieFileBackdropFromFile(object sender, RoutedEventArgs e) =>
            await _movieListViewModel.ChangeMovieFileBackdropFromFileCommand.ExecuteAsync(_movieListViewModel.SelectedMovieFile);

        private void RemoveMovieFileBackdrop(object sender, RoutedEventArgs e) =>
            _movieListViewModel.RemoveMovieFileBackdropCommand.Execute(_movieListViewModel.SelectedMovieFile);

        private void ManageMovieFileSubtitles(object sender, RoutedEventArgs e) =>
            _movieListViewModel.ManageMovieFileSubtitlesCommand.Execute(_movieListViewModel.SelectedMovieFile);

        private async void ChangeMovieFileSubtitle(object sender, RoutedEventArgs e) =>
            await _movieListViewModel.ChangeMovieFileSubtitleCommand.ExecuteAsync(_movieListViewModel.SelectedMovieFile);

        #endregion

        #region Movie Poster Functions

        private async void ChangeMoviePoster(object sender, RoutedEventArgs e) =>
            await _movieListViewModel.ChangeMoviePosterCommand.ExecuteAsync(_movieListViewModel.SelectedMovie);

        private async void ChangeMovieFilePoster(object sender, RoutedEventArgs e) =>
            await _movieListViewModel.ChangeMovieFilePosterCommand.ExecuteAsync(_movieListViewModel.SelectedMovieFile);

        private void RemoveMoviePoster(object sender, RoutedEventArgs e) =>
            _movieListViewModel.RemoveMoviePosterCommand.Execute(_movieListViewModel.SelectedMovie);

        #endregion

        #region Movie Backdrop Functions

        private async void ChangeMovieBackdrop(object sender, RoutedEventArgs e) =>
            await _movieListViewModel.ChangeMovieBackdropCommand.ExecuteAsync(_movieListViewModel.SelectedMovie);

        private async void ChangeMovieFileBackdrop(object sender, RoutedEventArgs e) =>
            await _movieListViewModel.ChangeMovieFileBackdropCommand.ExecuteAsync(_movieListViewModel.SelectedMovieFile);

        private void RemoveMovieBackdrop(object sender, RoutedEventArgs e) =>
            _movieListViewModel.RemoveMovieBackdropCommand.Execute(_movieListViewModel.SelectedMovie);

        #endregion

        #endregion

        #region Actor Thumb Images Function

        private async void ChangeActorThumb(object sender, RoutedEventArgs e) =>
            await (_selectedPerson!.IsMovieActor
                ? _movieListViewModel.ChangeActorThumbCommand.ExecuteAsync(_selectedPerson)
                : _tvShowListViewModel.ChangeActorThumbCommand.ExecuteAsync(_selectedPerson));

        #endregion

        #endregion


        #region TVDb Tab Routines

        private void OpenTVDb(object sender, RoutedEventArgs e) =>
            WebLinkHelper.OpenUrl(LibraryLinks.TvdbSeries(_tvShowListViewModel.SelectedTVShow!.ID, _tvShowListViewModel.SelectedTVShow.Name));

        #endregion

        #region TMDb Tab Routines

        private void OpenTMDb(object sender, RoutedEventArgs e) =>
            WebLinkHelper.OpenUrl(LibraryLinks.TmdbMovie(_movieListViewModel.SelectedMovie!.ID, _movieListViewModel.SelectedMovie.Name));

        #endregion

        #region Search Routines

        // The search box narrows its list as the text changes (see SearchTextBox); an empty box shows everything again.
        private void SearchTVShow(object sender, RoutedEventArgs e)
        {
            string text = tvShowListPanel.ListPanel.SearchBox.Text;
            SetFilter(tvShowListPanel.ListPanel.ItemsListView, item => item is TVShow show && LibrarySearch.Matches(show.Name, show.Year, show.GenreNames, text));
        }

        private void SearchMovie(object sender, RoutedEventArgs e)
        {
            string text = movieListPanel.ListPanel.SearchBox.Text;
            SetFilter(movieListPanel.ListPanel.ItemsListView, item => item is Movie movie && LibrarySearch.Matches(movie.Name, movie.Year, movie.GenreNames, text));
        }

        private static void SetFilter(ItemsControl list, Predicate<object> filter) =>
            CollectionViewSource.GetDefaultView(list.ItemsSource).Filter = filter;

        #endregion #endregion

    }
}
