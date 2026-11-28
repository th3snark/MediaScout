using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Helpers;
using MediaScout.Tests.Support;
using MediaScout.ViewModels.Settings;
using Xunit;

namespace MediaScout.Tests
{
    // Guards for the Settings dialog as a whole: every setting it shows is wired to the right saved setting, and every setting a preset
    // can carry can be changed in it.
    public class SettingsCoverageTests
    {
        // What each panel property is not: a view choice or a piece of state that is deliberately not a saved setting of the same name.
        private static readonly HashSet<string> NotSavedSettings =
        [
            "ShowAllKeys", "SelectedPreset", "TVFSWatcher", "MovieFSWatcher",
            "TMDBTestResult", "TMDBTestSucceeded", "TVDBTestResult", "TVDBTestSucceeded", "OpenSubtitlesTestResult", "OpenSubtitlesTestSucceeded",
        ];

        private static SettingsDialogViewModel NewDialog(InMemorySettingsStore store) =>
            new(store, new WeakReferenceMessenger(), new FakeSettingsHost(), new FakeSettingsInteraction(), new FakeCredentialTester(), new FakePresetService(), () => { });

        private static IEnumerable<(SettingsPanelViewModel Panel, PropertyInfo Property)> WritableProperties(SettingsDialogViewModel dialog) =>
            dialog.Panels.SelectMany(panel => panel.GetType()
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.DeclaringType == panel.GetType() && p.SetMethod is { IsPublic: true })
                .Select(p => (panel, p)));

        [Fact]
        public void EverySettingTheDialogShows_IsARealSavedSetting()
        {
            InMemorySettingsStore defaults = SettingsDefaults.CreateStore();
            string[] strays = [.. WritableProperties(NewDialog(defaults))
                .Where(x => !NotSavedSettings.Contains(x.Property.Name) && !SettingNames(defaults).Contains(x.Property.Name))
                .Select(x => $"{x.Panel.GetType().Name}.{x.Property.Name}")];

            Assert.Empty(strays);
        }

        private static HashSet<string> SettingNames(InMemorySettingsStore defaults)
        {
            // The folder lists have no default text, so they are not in the store the defaults builder fills; none is a writable property.
            System.Type settingsType = typeof(ISettingsStore).Assembly.GetType("MediaScout.Properties.Settings")!;
            System.Configuration.SettingsBase live = (System.Configuration.SettingsBase)settingsType.GetProperty("Default")!.GetValue(null)!;
            return [.. live.Properties.Cast<System.Configuration.SettingsProperty>().Select(p => p.Name)];
        }

        [Fact]
        public void EverySettingTheDialogShows_SavesWhenChanged_AndShowsAgainAfterAReload()
        {
            // A new value for each, chosen to be one the panel accepts (a few settings take only certain values).
            Dictionary<string, object> chosen = new()
            {
                ["TranscriptDockMode"] = "Floating",
                ["TranscriptExportFormat"] = "Json",
                ["StartTab"] = "TVSeries",
                ["SubtitleStorageLocation"] = "CustomFolder",
                ["SeasonNumZeroPadding"] = "4",
                ["SeasonFolderNumZeroPadding"] = "4",
                ["EpisodeNumZeroPadding"] = "5",
                ["AppFontSize"] = 20.0,
                ["FileNameReplaceChar"] = "~",
            };

            InMemorySettingsStore store = SettingsDefaults.CreateStore();
            SettingsDialogViewModel dialog = NewDialog(store);
            List<string> failures = [];
            int checkedCount = 0;

            foreach ((SettingsPanelViewModel panel, PropertyInfo property) in WritableProperties(dialog).Where(x => !NotSavedSettings.Contains(x.Property.Name)))
            {
                object? before = store[property.Name];
                object newValue = chosen.TryGetValue(property.Name, out object? picked) ? picked : property.PropertyType switch
                {
                    { } t when t == typeof(bool) => !(before is true),
                    { } t when t == typeof(int) => (before is int i ? i : 0) + 1,
                    { } t when t == typeof(double) => (before is double d ? d : 0) + 2,
                    _ => "changed " + property.Name,
                };

                property.SetValue(panel, newValue);
                panel.CommitPending();
                panel.Reload();

                object? shown = property.GetValue(panel);
                if (!Equals(shown, newValue))
                {
                    failures.Add($"{property.Name}: showed {shown ?? "null"} after being set to {newValue}");
                }

                if (Equals(store[property.Name], before))
                {
                    failures.Add($"{property.Name}: the saved setting did not change");
                }

                checkedCount++;
            }

            Assert.Empty(failures);
            Assert.True(checkedCount >= 70, $"only {checkedCount} settings were checked");
        }

        // The settings the dialog shows that a preset deliberately does not carry: folder paths belong to one machine, keys and
        // logins are secrets that must never land in a preset file someone might share, and the question Save asks is about presets
        // themselves (if it counted, ticking "Don't ask again" would mark the preset modified).
        private static readonly HashSet<string> NotInPresets =
        [
            "ImagesByNameLocation", "MovieDropBoxLocation", "TVDropBoxLocation", "CustomSubtitleFolder", // folder paths
            "TMDBAuthToken", "TVDBApiKey", "TVDBPin", "OpenSubtitlesUsername", "OpenSubtitlesPassword", // secrets
            "ConfirmPresetSave", // about presets
        ];

        // Anything else the dialog changes must count towards a preset, or changing it never marks the preset modified and Save says
        // there is nothing to save. A new setting fails here until it is added to the presets or, if it is a path or secret, above.
        [Fact]
        public void EverySettingTheDialogShows_IsCarriedByPresets_OrIsAPathOrSecret()
        {
            string[] missing = [.. WritableProperties(NewDialog(SettingsDefaults.CreateStore()))
                .Select(x => x.Property.Name)
                .Where(name => !NotSavedSettings.Contains(name) && !NotInPresets.Contains(name) && !PresetHelper.IncludedSettingNames.Contains(name))
                .Distinct()];

            Assert.Empty(missing);
        }

        [Fact]
        public void NoPathOrSecret_IsCarriedByPresets()
        {
            Assert.DoesNotContain(PresetHelper.IncludedSettingNames, NotInPresets.Contains);
        }

        [Fact]
        public void EverySettingAPresetCanCarry_CanBeChangedInTheSettingsDialog()
        {
            HashSet<string> shown = [.. WritableProperties(NewDialog(SettingsDefaults.CreateStore())).Select(x => x.Property.Name)];

            string[] missing = [.. PresetHelper.IncludedSettingNames.Where(name => !shown.Contains(name))];

            Assert.Empty(missing);
        }
    }
}
