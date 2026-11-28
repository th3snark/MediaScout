namespace MediaScout.Factories
{
    // Aggregates the per-dialog factories MainWindow needs, so MainWindow's constructor
    // takes one cohesive parameter instead of four separate factory parameters.
    public class MainWindowDialogFactories
    {
        public ProcessAllMoviesDialogFactory ProcessAllMoviesDialogFactory { get; }
        public ChangePersonImageDialogFactory ChangePersonImageDialogFactory { get; }
        public ChangeImageDialogFactory ChangeImageDialogFactory { get; }
        public ChangeTVBannerDialogFactory ChangeTVBannerDialogFactory { get; }
        public SettingsDialogFactory SettingsDialogFactory { get; }
        public MetadataServicesDialogFactory MetadataServicesDialogFactory { get; }

        public MainWindowDialogFactories(
           ProcessAllMoviesDialogFactory processAllMoviesDialogFactory,
           ChangePersonImageDialogFactory changePersonImageDialogFactory,
           ChangeImageDialogFactory changeImageDialogFactory,
           ChangeTVBannerDialogFactory changeTVBannerDialogFactory,
           SettingsDialogFactory settingsDialogFactory,
           MetadataServicesDialogFactory metadataServicesDialogFactory)
        {
            ProcessAllMoviesDialogFactory = processAllMoviesDialogFactory;
            ChangePersonImageDialogFactory = changePersonImageDialogFactory;
            ChangeImageDialogFactory = changeImageDialogFactory;
            ChangeTVBannerDialogFactory = changeTVBannerDialogFactory;
            SettingsDialogFactory = settingsDialogFactory;
            MetadataServicesDialogFactory = metadataServicesDialogFactory;
        }
    }
}
