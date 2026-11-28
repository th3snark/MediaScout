using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Shell;
using MediaScout.Factories;
using MediaScout.Helpers;
using Microsoft.Extensions.Logging;
using Velopack;

namespace MediaScout
{
    public partial class MediaScoutApp : Application
    {
        private int _selectedTabIndex = 1;

        // Set by the /Maximized command-line switch for this launch only; the StartMaximised setting is separate and persisted.
        private bool _startMaximisedSwitch;

        private readonly MainWindowFactory _mainWindowFactory = null!;
        private readonly ILogger<MediaScoutApp> _logger = null!;

        public TaskCompletionSource<bool> WindowReady { get; } = new TaskCompletionSource<bool>();

        public MediaScoutApp(MainWindowFactory mainWindowFactory, ILogger<MediaScoutApp> logger)
        {
            InitializeComponent();

            _mainWindowFactory = mainWindowFactory;
            _logger = logger;

            // Forensic capture only - none of these handlers suppress the crash; the app still
            // terminates as it does today, but now the failure is on disk before the process dies.
            DispatcherUnhandledException += (sender, e) =>
                _logger.LogCritical(e.Exception, "Unhandled exception on the UI dispatcher thread.");

            AppDomain.CurrentDomain.UnhandledException += (sender, e) =>
                _logger.LogCritical(e.ExceptionObject as Exception, "Unhandled exception (AppDomain).");

            TaskScheduler.UnobservedTaskException += (sender, e) =>
                _logger.LogCritical(e.Exception, "Unobserved task exception.");
        }

        // Never actually called - SingleInstanceManager.Main is the real entry point (see
        // <StartupObject> in MediaScout.csproj) and constructs this type through DI via the
        // constructor above. This private overload exists solely so the Main() that the WPF
        // ApplicationDefinition build action generates into MediaScoutApp.g.cs - which calls
        // `new MediaScoutApp()` - compiles. Private keeps it invisible to the DI container, whose
        // reflection-based constructor selection only considers public constructors.
        private MediaScoutApp()
        {
        }

        public MainWindow MyWindow { get; private set; } = null!;

        public JumpList Jumplist = null!;

        // The task-bar menu offers a shortcut to each tab; they start (or wake) MediaScout with the matching /Tab switch.
        private static JumpTask TabTask(string title, string description, string tabSwitch, string icon) => new()
        {
            ApplicationPath = Environment.ProcessPath,
            Arguments = $"/Tab:{tabSwitch}",
            IconResourcePath = Path.Combine(AppContext.BaseDirectory, "Resources", "Icon", icon),
            IconResourceIndex = 0,
            Title = title,
            Description = description,
        };

        private void SetUpJumpList()
        {
            Jumplist = new JumpList(
                [TabTask("Movies", "Open Movies Tab", "Movies", "movies.ico"), TabTask("TV Series", "Open TV Series Tab", "TVSeries", "tv-show.ico")],
                showFrequent: false,
                showRecent: false);

            JumpList.SetJumpList(Current, Jumplist);
        }

        public void App_WakeUp()
        {
            MyWindow.Show();
            MyWindow.Activate();

            // A window that was minimised would otherwise stay on the task bar.
            if (MyWindow.WindowState is WindowState.Minimized)
            {
                MyWindow.WindowState = WindowState.Normal;
            }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            // Seeding already happened in SingleInstanceManager.Main, before Properties.Settings.Default
            // was first touched by ConfigureAppConfiguration - by the time OnStartup runs, Settings.Default
            // has already been read, so calling SeedIfNeeded() again here would be a no-op.
            MediaScout.Properties.Settings settings = MediaScout.Properties.Settings.Default;

            // The splash screen is the About window, shown while everything else loads.
            AboutDialog splash = new(true)
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Topmost = true
            };
            splash.Show();

            base.OnStartup(e);

            PresetHelper.MigrateLegacyBuiltInPresetFileNames();
            PresetHelper.EnsureStockPresetsSeeded();
            SetUpJumpList();

            // Settings.StartTab supplies the default; a /Tab:... command-line argument still takes priority.
            _selectedTabIndex = settings.StartTab == "TVSeries" ? 2 : 1;
            ProcessArgs(e.Args, true);

            MyWindow = _mainWindowFactory.Create(_selectedTabIndex);
            MainWindow = MyWindow;

            if (settings.FirstRun)
            {
                splash.Close();
                new Wizard.Wizard().ShowDialog();
                if (AppRestartHelper.IsRestarting)
                {
                    // Finishing the wizard with a key restarts the app; the main window below would be shown on one that is closing.
                    return;
                }

                settings.FirstRun = false;
            }

            if (_startMaximisedSwitch || settings.StartMaximised)
            {
                MyWindow.WindowState = WindowState.Maximized;
            }

            MyWindow.Show();

            if (SettingsBackupHelper.LastScanHadFailures)
            {
                MyWindow.TVScout_Message(
                    "Settings recovery scan hit a permissions/IO problem and may not have found a usable backup - see Settings if folders you previously configured are missing.",
                    MediaScoutMessage.MessageType.Error, Models.TranscriptContext.None);
            }

            WindowReady.TrySetResult(true);

            if (splash.IsLoaded)
            {
                splash.Close();
            }

            _ = CheckForUpdatesOnStartupAsync();
        }

        private async Task CheckForUpdatesOnStartupAsync()
        {
            if (!MediaScout.Properties.Settings.Default.CheckForUpdatesOnStartup)
            {
                return;
            }

            try
            {
                UpdateManager updateManager = UpdateHelper.CreateUpdateManager();
                if (!updateManager.IsInstalled)
                {
                    return;
                }

                UpdateInfo? updateInfo = await updateManager.CheckForUpdatesAsync();
                if (updateInfo != null)
                {
                    UpdateDialog dlg = new(updateInfo)
                    {
                        Owner = MyWindow
                    };
                    dlg.Show();
                }
            }
            catch
            {
                // Silent background check: never interrupt startup with an update-check failure.
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            Helpers.SettingsBackupHelper.SyncToCanonicalBackup();
            base.OnExit(e);
        }

        /// <summary>
        /// Carries out the switches MediaScout was started with (first copy) or that a second copy passed to this one. Returns
        /// false, after saying so, when any of them is not understood or makes no sense for that copy.
        /// </summary>
        public bool ProcessArgs(string[] args, bool IsfirstInstance)
        {
            bool success = true;
            foreach (StartupAction action in CommandLine.Parse(args))
            {
                success &= Perform(action, IsfirstInstance);
            }

            if (!success)
            {
                AppMessageBox.Show("Invalid Arguments", MessageCaptions.Error);
            }

            return success;
        }

        // A first copy only records what it was asked for, because its window does not exist yet; a second copy's switches are
        // handed to the running one, which acts on them. Pause and cancel mean nothing to a copy that is not running anything.
        private bool Perform(StartupAction action, bool isFirstInstance)
        {
            switch (action)
            {
                case StartupAction.Maximize when isFirstInstance:
                    _startMaximisedSwitch = true;
                    return true;
                case StartupAction.Maximize:
                    MyWindow.WindowState = WindowState.Maximized;
                    return true;

                case StartupAction.ShowMovies:
                case StartupAction.ShowTVSeries:
                case StartupAction.ShowUnknownTab:
                    if (action != StartupAction.ShowUnknownTab)
                    {
                        _selectedTabIndex = action == StartupAction.ShowMovies ? 1 : 2;
                    }

                    if (!isFirstInstance)
                    {
                        MyWindow.ActivateTab(_selectedTabIndex);
                    }

                    return action != StartupAction.ShowUnknownTab;

                case StartupAction.Pause when !isFirstInstance:
                    MyWindow.TogglePause();
                    return true;
                case StartupAction.Cancel when !isFirstInstance:
                    MyWindow.CancelCurrentItem(null);
                    return true;
                case StartupAction.CancelAll when !isFirstInstance:
                    MyWindow.AbortAllThreads();
                    return true;

                default:
                    return false;
            }
        }
    }
}
