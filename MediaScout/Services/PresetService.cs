using System.Collections.Generic;
using System.Linq;
using MediaScout.Helpers;
using MediaScout.Models;
using MediaScout.ViewModels.Settings;

namespace MediaScout.Services
{
    /// <summary>The real thing: the presets in their folder, applied to the live user settings.</summary>
    public sealed class PresetService : IPresetService
    {
        public IReadOnlyList<Preset> List() => PresetHelper.ListPresets();

        public IReadOnlyList<string> BuiltInPresetNames => [.. new[] { PresetHelper.DefaultPresetName }.Concat(PresetHelper.StockPresetNames)];

        public Dictionary<string, object> CaptureCurrentSettings() => PresetHelper.CaptureCurrentSettings();

        public void ApplyToLiveSettings(Dictionary<string, object> values) => PresetHelper.ApplyToLiveSettings(values);

        public void Save(Preset preset) => PresetHelper.SavePreset(preset);

        public void Delete(string fileName) => PresetHelper.DeletePreset(fileName);

        public void RestoreBuiltInPresets() => PresetHelper.RestoreBuiltInPresets();

        public string EnsurePresetsFolder()
        {
            PresetHelper.EnsureFolderExists();
            return PresetHelper.PresetsFolder;
        }
    }
}
