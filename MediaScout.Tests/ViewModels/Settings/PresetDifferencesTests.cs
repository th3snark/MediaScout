using System.Collections.Generic;
using System.Text.Json;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    // What counts as "changed since the preset was saved": the title bar's "(modified)", the Presets tab's list of changes and whether
    // Save has anything to save. A preset read back from its file holds JsonElements; the live settings are plain values.
    public class PresetDifferencesTests
    {
        // Every preset setting's live value, as CaptureCurrentSettings gives it, with a few chosen ones replaced.
        private static Dictionary<string, object> Live(params (string Name, object Value)[] values)
        {
            Dictionary<string, object> live = PresetHelper.CaptureDeclaredDefaults();
            foreach ((string name, object value) in values)
            {
                live[name] = value;
            }

            return live;
        }

        // The same settings written to a preset file and read back, as PresetHelper does.
        private static Dictionary<string, object> SavedAndReadBack(Dictionary<string, object> settings) =>
            JsonSerializer.Deserialize<Dictionary<string, object>>(JsonSerializer.Serialize(settings))!;

        [Theory]
        [InlineData("KeepSessionBadges")]
        [InlineData("ShowSessionBadges")]
        [InlineData("StartMaximised")]
        public void TickingADisplayOption_CountsAsAChange(string name)
        {
            Dictionary<string, object> saved = SavedAndReadBack(Live((name, false)));

            Assert.Equal([name], PresetHelper.Differences(saved, Live((name, true))));
        }

        [Fact]
        public void TheFontSizeStartTabAndDockMode_CountAsChanges()
        {
            Dictionary<string, object> saved = SavedAndReadBack(Live(("AppFontSize", 14.0), ("StartTab", "Movies"), ("TranscriptDockMode", "Bottom")));

            Assert.Equal(
                ["StartTab", "AppFontSize", "TranscriptDockMode"],
                PresetHelper.Differences(saved, Live(("AppFontSize", 16.5), ("StartTab", "TVSeries"), ("TranscriptDockMode", "Floating"))));
        }

        [Fact]
        public void APresetReadBackFromItsFile_MatchesTheSettingsItWasSavedFrom()
        {
            Dictionary<string, object> live = Live(("AppFontSize", 16.5), ("KeepSessionBadges", true), ("TranscriptDockMode", "Left"));

            Assert.Empty(PresetHelper.Differences(SavedAndReadBack(live), live));
        }

        [Fact]
        public void APresetSavedBeforeASettingWasCarried_DoesNotLookChanged()
        {
            Dictionary<string, object> older = SavedAndReadBack(Live());
            older.Remove("KeepSessionBadges");

            Assert.Empty(PresetHelper.Differences(older, Live(("KeepSessionBadges", true))));
        }
    }
}
