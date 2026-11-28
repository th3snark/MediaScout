using System;
using System.Threading.Tasks;
using Velopack;

namespace MediaScout.Helpers
{
    /// <summary>An update that can be installed: its version, and the client's own handle for fetching and applying it.</summary>
    public sealed record UpdateOffer(string Version, object Handle);

    /// <summary>The part of the update mechanism the update dialog needs, so its flow can be exercised without an installed copy.</summary>
    public interface IUpdateClient
    {
        /// <summary>False for a build that is run from the repo or a folder rather than installed - there is nothing to update.</summary>
        bool IsInstalled { get; }

        string CurrentVersion { get; }

        /// <summary>The newer release, or null when this is the latest.</summary>
        Task<UpdateOffer?> CheckForUpdatesAsync();

        /// <summary>Downloads the update, reporting percent complete.</summary>
        Task DownloadAsync(UpdateOffer offer, Action<int> progress);

        /// <summary>Exits and relaunches the process to apply the downloaded update.</summary>
        void ApplyAndRestart(UpdateOffer offer);
    }

    /// <summary>The real thing: Velopack's update manager against MediaScout's release feed.</summary>
    public sealed class VelopackUpdateClient : IUpdateClient
    {
        private readonly UpdateManager _manager = UpdateHelper.CreateUpdateManager();

        public bool IsInstalled => _manager.IsInstalled;

        public string CurrentVersion => _manager.CurrentVersion?.ToString() ?? string.Empty;

        public async Task<UpdateOffer?> CheckForUpdatesAsync()
        {
            UpdateInfo? info = await _manager.CheckForUpdatesAsync();
            return info == null ? null : new UpdateOffer(info.TargetFullRelease.Version.ToString(), info);
        }

        public Task DownloadAsync(UpdateOffer offer, Action<int> progress) => _manager.DownloadUpdatesAsync((UpdateInfo)offer.Handle, progress);

        public void ApplyAndRestart(UpdateOffer offer) => _manager.ApplyUpdatesAndRestart(((UpdateInfo)offer.Handle).TargetFullRelease);
    }
}
