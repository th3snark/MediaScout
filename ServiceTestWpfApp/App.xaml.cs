using MediaScout.MetadataService.TMDB.v3.DependencyInjection;
using MediaScout.MetadataService.TVDB.v4.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ServiceTestWpfApp.ViewModel;
using System;
using System.Windows;

namespace ServiceTestWpfApp
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;

            var services = CreateHostBuilder(e.Args).Build().Services;

            services.GetService<MainWindow>()!.Show();
        }

        public static IHostBuilder CreateHostBuilder(string[] args) =>
           Host.CreateDefaultBuilder(args)
               .ConfigureAppConfiguration((context, configurationBuilder) =>
               {
                   configurationBuilder.AddUserSecrets<App>();

                   var configuration = configurationBuilder.Build();
                   configurationBuilder.Build();
               })
               .ConfigureServices((context, services) =>
               {
                   var configuration = context.Configuration;

                   //Movie Service
                   services.AddTMDBMetadataService();

                   //TV Show Service V4
                   services.AddTVDBMetadataServiceV4(options =>
                 {
                     options.ApiKey = configuration["Services:TVDBServiceSettingsV4:ApiKey"];
                     options.Pin = configuration["Services:TVDBServiceSettingsV4:Pin"];
                 });

                   services.AddTransient<TmdbMoviesTabViewModel>();
                   services.AddTransient<TmdbTvShowsTabViewModel>();
                   services.AddTransient<TvdbSeriesTabViewModel>();
                   services.AddTransient<MainWindowViewModel>();
                   services.AddTransient<MainWindow>();
               })
               .ConfigureLogging((context, logging) =>
               {
                   logging.ClearProviders();

                   var configuration = context.Configuration;
                   logging.AddConfiguration(configuration.GetSection("Logging"));
                   logging.AddDebug();
               });

        private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            var message = @$"
An unhandled application exception has been detected. Please report this event to the application support team.

{e.ExceptionObject}".Trim();

            System.Windows.MessageBox.Show(message, "Unhandled Application Exception", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
