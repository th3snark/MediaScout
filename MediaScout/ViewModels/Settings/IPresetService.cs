using System.Collections.Generic;
using MediaScout.Models;

namespace MediaScout.ViewModels.Settings
{
    /// <summary>The saved presets, so the Presets panel can be exercised without the presets folder or the live settings.</summary>
    public interface IPresetService
    {
        IReadOnlyList<Preset> List();

        /// <summary>The names of the presets MediaScout ships with, which Restore Built-in Presets recreates.</summary>
        IReadOnlyList<string> BuiltInPresetNames { get; }

        Dictionary<string, object> CaptureCurrentSettings();

        /// <summary>Makes the preset's values the live settings.</summary>
        void ApplyToLiveSettings(Dictionary<string, object> values);

        void Save(Preset preset);

        void Delete(string fileName);

        void RestoreBuiltInPresets();

        /// <summary>The presets folder, created if it is not there yet.</summary>
        string EnsurePresetsFolder();
    }
}
