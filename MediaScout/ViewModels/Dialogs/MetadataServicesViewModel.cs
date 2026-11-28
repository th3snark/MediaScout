using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaScout.MetadataService.Common;
using MediaScout.MetadataService.TMDB.v3;
using MediaScout.MetadataService.TVDB.v4;

namespace MediaScout.ViewModels.Dialogs
{
    /// <summary>
    /// Details of the TMDB and TVDB metadata services this build uses, and how current each is against its provider. The two live
    /// checks run concurrently and independently, without holding up the dialog - a slow or failed TVDB check never delays or hides
    /// the TMDB result (and vice versa).
    /// </summary>
    public sealed class MetadataServicesViewModel : ObservableObject
    {
        public MetadataServicesViewModel(ITMDBMetadataService tmdb, ITVDBMetadataService tvdb)
        {
            Tmdb = new MetadataServiceStatus(tmdb, tmdb.Version, tmdb.BuiltAgainstApiVersion, tmdb.GetLatestApiSpecVersionAsync, "The Movie Database (TMDb) API", "TMDb");
            Tvdb = new MetadataServiceStatus(tvdb, tvdb.Version, tvdb.BuiltAgainstApiVersion, tvdb.GetLatestApiSpecVersionAsync, "TVDB API V4", "TVDB");
            Services = [Tmdb, Tvdb];
        }

        public MetadataServiceStatus Tmdb { get; }

        public MetadataServiceStatus Tvdb { get; }

        /// <summary>The two services in the order the dialog lists them, so one template shows both.</summary>
        public System.Collections.Generic.IReadOnlyList<MetadataServiceStatus> Services { get; }

        /// <summary>Starts both live checks; neither waits for the other.</summary>
        public Task CheckAllAsync() => Task.WhenAll(Tmdb.CheckAsync(forceRefresh: false), Tvdb.CheckAsync(forceRefresh: false));
    }

    /// <summary>Where a service's live check has got to; the dialog shows it as words and colours it.</summary>
    public enum SpecStatus
    {
        /// <summary>The check is running (or has not started).</summary>
        Checking,

        /// <summary>The latest published spec is the one this build was made against (or older).</summary>
        UpToDate,

        /// <summary>The provider has published a newer spec than this build was made against.</summary>
        NewerAvailable,

        /// <summary>The check worked but the two versions could not be compared.</summary>
        Unknown,

        /// <summary>The check failed (offline, blocked, no answer).</summary>
        Unavailable,
    }

    /// <summary>One service's version lines and its live "latest published spec version" check.</summary>
    public sealed partial class MetadataServiceStatus : ObservableObject
    {
        private readonly Func<bool, Task<ApiSpecVersionInfo>> _check;
        private readonly string _builtAgainst;

        public MetadataServiceStatus(object service, string apiMajorVersion, string builtAgainst, Func<bool, Task<ApiSpecVersionInfo>> check, string title = "", string shortName = "")
        {
            _check = check;
            _builtAgainst = builtAgainst;
            Title = title;
            RefreshName = string.IsNullOrEmpty(shortName) ? "Refresh" : $"Refresh {shortName}";
            ApiVersion = apiMajorVersion;
            BuiltAgainst = builtAgainst;
            LibraryVersion = FormatLibraryVersion(service);
        }

        /// <summary>The card's heading, for example "TVDB API V4".</summary>
        public string Title { get; }

        /// <summary>What a screen reader calls this card's Refresh button ("Refresh TVDB"), since both buttons just read "Refresh".</summary>
        public string RefreshName { get; }

        // The three fixed lines hold just the value; the dialog supplies the labels, so the values line up in a column.
        public string ApiVersion { get; }

        public string BuiltAgainst { get; }

        public string LibraryVersion { get; }

        /// <summary>The latest published spec version and when it was checked, or a dash until there is one.</summary>
        [ObservableProperty]
        public partial string LatestSpec { get; set; } = NoValue;

        /// <summary>Where the check has got to, as words ("Up to date", "Newer spec published", ...).</summary>
        [ObservableProperty]
        public partial string StatusText { get; set; } = "Checking...";

        [ObservableProperty]
        public partial SpecStatus Status { get; set; } = SpecStatus.Checking;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
        public partial bool IsChecking { get; set; }

        // Reflects off the resolved instance's own runtime type - DI always hands back the concrete
        // TMDBMetadataService/TVDBMetadataService, which lives in the same single-assembly csproj as its interface, so
        // GetType().Assembly is always the correct assembly to read.
        public static string FormatLibraryVersion(object metadataService)
        {
            Version? version = metadataService.GetType().Assembly.GetName().Version;
            return version != null
                ? $"{version.Major}.{version.Minor}.{version.Build}"
                : "Unknown";
        }

        public async Task CheckAsync(bool forceRefresh)
        {
            IsChecking = true;
            LatestSpec = NoValue;
            SetStatus(SpecStatus.Checking);

            // The check is best-effort and shown on its own: whatever goes wrong, the answer is "Unable to check", never an error
            // that could stop the dialog.
            ApiSpecVersionInfo? result = null;
            try
            {
                result = await _check(forceRefresh);
            }
            catch (Exception)
            {
                // Falls through to "Unable to check".
            }

            if (result is { Success: true })
            {
                LatestSpec = $"{result.Version} (checked {result.CheckedAtUtc.ToLocalTime():g})";
                SetStatus(Compare(result.Version, _builtAgainst));
            }
            else
            {
                LatestSpec = NoValue;
                SetStatus(SpecStatus.Unavailable);
            }

            IsChecking = false;
        }

        private const string NoValue = "-";

        private void SetStatus(SpecStatus status)
        {
            Status = status;
            StatusText = status switch
            {
                SpecStatus.UpToDate => "Up to date",
                SpecStatus.NewerAvailable => "Newer spec published",
                SpecStatus.Unknown => "Published version could not be compared",
                SpecStatus.Unavailable => "Unable to check",
                _ => "Checking...",
            };
        }

        /// <summary>Whether the published spec is newer than the one this build was made against (compared as dotted numbers).</summary>
        public static SpecStatus Compare(string? latest, string? builtAgainst) =>
            Version.TryParse(latest, out Version? published) && Version.TryParse(builtAgainst, out Version? built)
                ? (Normalise(published) > Normalise(built) ? SpecStatus.NewerAvailable : SpecStatus.UpToDate)
                : SpecStatus.Unknown;

        // .NET treats "3.0" as older than "3.0.0" (a missing part counts as -1), but for a spec version they are the same.
        private static Version Normalise(Version version) => new(version.Major, version.Minor, Math.Max(version.Build, 0), Math.Max(version.Revision, 0));

        [RelayCommand(CanExecute = nameof(CanRefresh))]
        private Task Refresh() => CheckAsync(forceRefresh: true);

        private bool CanRefresh() => !IsChecking;
    }
}
