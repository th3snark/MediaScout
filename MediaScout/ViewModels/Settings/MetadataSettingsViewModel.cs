using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Messages;

namespace MediaScout.ViewModels.Settings
{
    /// <summary>The Metadata panel: how titles are searched for and which metadata file formats are written.</summary>
    public sealed class MetadataSettingsViewModel : SettingsPanelViewModel
    {
        public MetadataSettingsViewModel(ISettingsStore store, IMessenger messenger)
            : base(store, messenger)
        {
        }

        /// <summary>A regular expression; matches are removed from a folder or file name before it is used as a search term.</summary>
        public string SearchTermFilters
        {
            get => GetText();
            set => SetText(value);
        }

        public bool ForceUpdate
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool AutoSelectMovieTitle
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool AutoSelectTVShowTitle
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool ForceEnterSearchTerm
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool SaveXBMCMeta
        {
            get => Get<bool>();
            set
            {
                if (Set(value))
                {
                    Messenger.Send(new SaveFormatSettingsChangedMessage());
                }
            }
        }

        public bool SaveMyMoviesMeta
        {
            get => Get<bool>();
            set
            {
                if (Set(value))
                {
                    Messenger.Send(new SaveFormatSettingsChangedMessage());
                }
            }
        }

        /// <summary>
        /// Silent Mode on the General panel also stops the prompts that choose a title or ask for a search term (and off asks for the
        /// search term again), so those follow it.
        /// </summary>
        public void ApplySilentModeCascade(bool silentModeEnabled)
        {
            AutoSelectMovieTitle = silentModeEnabled;
            AutoSelectTVShowTitle = silentModeEnabled;
            ForceEnterSearchTerm = !silentModeEnabled;
        }
    }
}
