using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace MediaScout.Models
{
    public sealed class Preset
    {
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;

        // The drop-down items are Preset objects; assistive technology and UI automation read an item's ToString().
        public override string ToString() => Name;

        public string MediaScoutVersion { get; set; } = string.Empty;
        public Dictionary<string, object> Settings { get; set; } = [with(StringComparer.Ordinal)];

        // Set by PresetHelper from the file it was loaded/saved as - not persisted itself, since
        // it's derived from Name via sanitization rather than independent state.
        [JsonIgnore]
        public string FileName { get; set; } = string.Empty;

        [JsonIgnore]
        public bool IsDefault => string.Equals(Name, Helpers.PresetHelper.DefaultPresetName, StringComparison.OrdinalIgnoreCase);

        /// <summary>One of the presets MediaScout ships with (Default and the stock ones). They are rewritten on an update and by Restore Built-in Presets, so a save must never go to them.</summary>
        [JsonIgnore]
        public bool IsBuiltIn => IsDefault
            || Helpers.PresetHelper.StockPresetNames.Contains(Name, StringComparer.OrdinalIgnoreCase);

        [JsonIgnore]
        public string DisplayLabel => IsBuiltIn ? $"{Name} (built-in)" : Name;
    }
}
