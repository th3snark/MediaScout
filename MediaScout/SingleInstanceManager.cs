using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using MediaScout.MetadataService.OpenSubtitles.DependencyInjection;
using MediaScout.MetadataService.TMDB.v3.DependencyInjection;
using MediaScout.MetadataService.TVDB.v4.DependencyInjection;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Factories;
using MediaScout.Helpers;
using MediaScout.Logging;
using MediaScout.Scouts;
using MediaScout.Services;
using MediaScout.ViewModels;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Net.Http;
using Velopack;

namespace MediaScout
{
    /// <summary>
    /// Replaces the old Microsoft.VisualBasic.ApplicationServices.WindowsFormsApplicationBase-based
    /// single-instance mechanism, which relied on .NET Remoting internally and has no equivalent on
    /// modern .NET. A named Mutex detects whether an instance is already running; a named pipe
    /// forwards command-line args to it, reproducing the old OnStartupNextInstance contract
    /// (MediaScoutApp.App_WakeUp + MediaScoutApp.ProcessArgs(args, false)).
    /// Also builds the Generic Host that provides DI (metadata services, image download helper,
    /// and the named-pipe listener as a hosted service) to MediaScoutApp/MainWindow.
    /// </summary>
    public static class SingleInstanceManager
    {
        private const string MutexName = "Global\\MediaScout-9F1B7B2E-4C0E-4A9A-9E90-6B1E8B9C2B3A-SingleInstance";
        private const string PipeName = "MediaScout-9F1B7B2E-4C0E-4A9A-9E90-6B1E8B9C2B3A-Pipe";

        [STAThread]
        public static void Main(string[] args)
        {
            // Must run before anything else: handles Velopack's install/update/uninstall
            // lifecycle events (e.g. closing this process before an upgrade installs) and
            // returns immediately for a normal launch.
            VelopackApp.Build().Run();

            using Mutex mutex = new(true, MutexName + UserDataLocations.InstanceSuffix, out bool createdNew);

            if (!createdNew)
            {
                SendArgsToRunningInstance(args);
                return;
            }

            // Must run before Properties.Settings.Default is touched anywhere - including by the
            // ConfigureAppConfiguration callback just below, which reads it for Service Authentication
            // overrides. See SettingsBackupHelper's own doc comment: a version bump moves user-scoped
            // settings to a new per-version user.config folder, and ApplicationSettingsBase caches
            // whatever it finds there on its first (and only) lazy load for this process's lifetime -
            // seeding must land on disk before that first read, not after.
            SettingsBackupHelper.SeedIfNeeded();

            IHost host = Host.CreateDefaultBuilder(args)
               .ConfigureAppConfiguration(configurationBuilder =>
               {
                   configurationBuilder.AddUserSecrets<MediaScoutApp>();

                   // Credentials entered via the Settings dialog's Service Authentication tab (or the
                   // first-run wizard's API Keys step) take precedence over appsettings.json's
                   // "USER-SECRET" placeholders and any dev-machine user-secrets, since this is the
                   // only credential source an end-user install actually has. Only override keys the
                   // user has actually filled in, so a blank field doesn't clobber a dev-machine
                   // user-secrets value with an empty string.
                   var overrides = new Dictionary<string, string?>();
                   void AddIfSet(string key, string value)
                   {
                       if (!string.IsNullOrWhiteSpace(value))
                       {
                           overrides[key] = value;
                       }
                   }
                   AddIfSet("Services:TMDBServiceSettingsV3:AuthToken", Properties.Settings.Default.TMDBAuthToken);
                   AddIfSet("Services:TVDBServiceSettingsV4:ApiKey", Properties.Settings.Default.TVDBApiKey);
                   AddIfSet("Services:TVDBServiceSettingsV4:Pin", Properties.Settings.Default.TVDBPin);
                   // OpenSubtitles is different: its application key is built into the release (their terms allow one key per
                   // application, not one per user), and the user signs in with their own account instead.

                   configurationBuilder.AddInMemoryCollection(overrides);
               })
               .ConfigureServices((context, services) =>
               {
                   var configuration = context.Configuration;

                   services.AddTMDBMetadataService();

                   services.AddTVDBMetadataServiceV4(options =>
                {
                    options.ApiKey = configuration["Services:TVDBServiceSettingsV4:ApiKey"];
                    options.Pin = configuration["Services:TVDBServiceSettingsV4:Pin"];
                });

                   services.AddOpenSubtitlesMetadataService(options =>
                {
                    OpenSubtitlesAccess.ApplicationKey = OpenSubtitlesAccess.ResolveApplicationKey(configuration["Services:OpenSubtitlesServiceSettings:ApiKey"]);
                    OpenSubtitlesAccess.Available = OpenSubtitlesAccess.HasKey(OpenSubtitlesAccess.ApplicationKey);
                    // A build from source has no key; the service still has to be constructible, and the app reports subtitles as unavailable.
                    options.ApiKey = OpenSubtitlesAccess.Available ? OpenSubtitlesAccess.ApplicationKey : "unconfigured";
                    options.Username = Properties.Settings.Default.OpenSubtitlesUsername;
                    options.Password = SecretProtector.Unprotect(Properties.Settings.Default.OpenSubtitlesPassword);
                    options.UserAgent = $"MediaScout v{typeof(SingleInstanceManager).Assembly.GetName().Version}";
                });

                   services.AddHttpClient<ImageDownloadHelper>();

                   // No typed HttpClient of its own - fetches via the already-registered, already
                   // authenticated IOpenSubtitlesMetadataService rather than a second independent client.
                   services.AddSingleton<SubtitleDownloadHelper>();

                   services.AddSingleton<IDialogService, DialogService>();
                   services.AddSingleton<OperationBarViewModel>();
                   services.AddSingleton<IOperationsEngine, OperationsEngine>();
                   services.AddSingleton<IMetadataSearchService, MetadataSearchService>();
                   services.AddSingleton<IPosterListService, PosterListService>();
                   services.AddSingleton<IImagePickerService, ImagePickerService>();
                   services.AddSingleton<ITVScoutFactory, TVScoutFactory>();
                   services.AddSingleton<IMovieScoutFactory, MovieScoutFactory>();
                   services.AddSingleton<IMessenger>(WeakReferenceMessenger.Default);
                   services.AddSingleton<TranscriptViewModel>();
                   services.AddSingleton<MovieListViewModel>();
                   services.AddSingleton<TVShowListViewModel>();
                   services.AddSingleton<StatusBarViewModel>();
                   services.AddSingleton(SessionActivityStore.Current);
                   services.AddSingleton<SessionActivityRecorder>();

                   services.AddSingleton<MediaScoutApp>();
                   services.AddSingleton<MainWindowFactory>();
                   services.AddSingleton<MainWindowDialogFactories>();
                   services.AddSingleton<ProcessAllMoviesDialogFactory>();
                   services.AddSingleton<ChangePersonImageDialogFactory>();
                   services.AddSingleton<ChangeImageDialogFactory>();
                   services.AddSingleton<ChangeTVBannerDialogFactory>();
                   services.AddSingleton<SettingsDialogFactory>();
                   services.AddSingleton<MetadataServicesDialogFactory>();
                   services.AddHostedService<PipeServerHostedService>();

                   // No-op unless the UI tests set MEDIASCOUT_TEST_ROOT and MEDIASCOUT_TEST_SERVICES (scripted fake metadata, no network).
                   UiTestHooks.Apply(services);
               })
               .ConfigureLogging((context, logging) =>
               {
                   logging.ClearProviders();
                   logging.AddConfiguration(context.Configuration.GetSection("Logging"));
                   logging.AddDebug();
                   logging.Services.AddSingleton<ILoggerProvider, FileLoggerProvider>();
               })
               .Build();

            using (host)
            {
                MediaScoutApp app = host.Services.GetRequiredService<MediaScoutApp>();
                app.ShutdownMode = System.Windows.ShutdownMode.OnMainWindowClose;

                ImageLoader.Initialize(host.Services.GetRequiredService<IHttpClientFactory>(), host.Services.GetRequiredService<IMessenger>());

                // Starts listening for what the user does to each item (the session badges); built here because nothing else asks for it.
                host.Services.GetRequiredService<SessionActivityRecorder>();

                host.StartAsync().GetAwaiter().GetResult();

                app.Run();

                host.StopAsync().GetAwaiter().GetResult();
            }
        }

        private static void SendArgsToRunningInstance(string[] args)
        {
            try
            {
                using (NamedPipeClientStream client = new(".", PipeName + UserDataLocations.InstanceSuffix, PipeDirection.Out, PipeOptions.CurrentUserOnly))
                {
                    client.Connect(2000);
                    using (StreamWriter writer = new(client, Encoding.UTF8))
                    {
                        writer.Write(string.Join("\n", args));
                        writer.Flush();
                    }
                }
            }
            catch (Exception)
            {
                // Best-effort: if the running instance can't be reached in time, this
                // second launch simply exits without forwarding its arguments.
            }
        }
    }
}
