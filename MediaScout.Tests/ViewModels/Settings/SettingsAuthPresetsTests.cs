using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Helpers;
using MediaScout.Models;
using MediaScout.Tests.Support;
using MediaScout.ViewModels.Settings;
using Xunit;

namespace MediaScout.Tests
{
    // The Service Authentication and Presets panels of the Settings dialog, driven through their view models.
    public class SettingsAuthPresetsTests
    {
        private readonly WeakReferenceMessenger _messenger = new();
        private readonly FakeSettingsHost _host = new();
        private readonly FakeSettingsInteraction _interaction = new();
        private readonly FakeCredentialTester _tester = new();
        private readonly FakePresetService _presets = new();

        #region Service authentication

        private InMemorySettingsStore Keys() => new InMemorySettingsStore().With("TMDBAuthToken", "tmdb").With("TVDBApiKey", "tvdbkey").With("TVDBPin", "1234").With("OpenSubtitlesUsername", "os-user").With("OpenSubtitlesPassword", SecretProtector.Protect("os-pass"));

        private ServiceAuthenticationSettingsViewModel Auth(InMemorySettingsStore store) => new(store, _messenger, _interaction, _tester);

        [Fact]
        public void Auth_ShowsTheSavedKeys()
        {
            ServiceAuthenticationSettingsViewModel vm = Auth(Keys());

            Assert.Equal("tmdb", vm.TMDBAuthToken);
            Assert.Equal("tvdbkey", vm.TVDBApiKey);
            Assert.Equal("1234", vm.TVDBPin);
            Assert.Equal("os-user", vm.OpenSubtitlesUsername);
            Assert.Equal("os-pass", vm.OpenSubtitlesPassword);
            Assert.False(vm.IsRestartRequired);
        }

        [Fact]
        public void Auth_AKeyThatWasNeverSet_IsEmpty()
        {
            ServiceAuthenticationSettingsViewModel vm = Auth(new InMemorySettingsStore());

            Assert.Equal(string.Empty, vm.TMDBAuthToken);
            Assert.Equal(string.Empty, vm.OpenSubtitlesUsername);
            Assert.Equal(string.Empty, vm.OpenSubtitlesPassword);
        }

        [Theory]
        [InlineData("TMDBAuthToken")]
        [InlineData("TVDBApiKey")]
        [InlineData("TVDBPin")]
        [InlineData("OpenSubtitlesUsername")]
        public void Auth_EachKeySavesAsItIsTyped(string setting)
        {
            InMemorySettingsStore store = Keys();
            ServiceAuthenticationSettingsViewModel vm = Auth(store);

            vm.GetType().GetProperty(setting)!.SetValue(vm, "new-value");

            Assert.Equal("new-value", store[setting]);
            Assert.Equal(1, store.SaveCount);
        }

        [Fact]
        public void Auth_ANullKey_IsSavedAsEmpty()
        {
            InMemorySettingsStore store = Keys();
            ServiceAuthenticationSettingsViewModel vm = Auth(store);

            vm.TMDBAuthToken = null!;

            Assert.Equal(string.Empty, store["TMDBAuthToken"]);
        }

        [Fact]
        public void Auth_Restart_IsOnlyOfferedWhileAKeyDiffersFromWhenTheDialogOpened()
        {
            ServiceAuthenticationSettingsViewModel vm = Auth(Keys());
            ChangeLog changes = new(vm);
            Assert.False(vm.RestartNowCommand.CanExecute(null));

            vm.TVDBPin = "9999";

            Assert.True(vm.IsRestartRequired);
            Assert.True(vm.RestartNowCommand.CanExecute(null));
            Assert.True(changes.Saw(nameof(vm.IsRestartRequired)));

            vm.TVDBPin = "1234"; // back to what it was
            Assert.False(vm.IsRestartRequired);
            Assert.False(vm.RestartNowCommand.CanExecute(null));
        }

        [Fact]
        public void Auth_RestartNow_RestartsTheApplication()
        {
            ServiceAuthenticationSettingsViewModel vm = Auth(Keys());
            vm.OpenSubtitlesUsername = "changed";

            vm.RestartNowCommand.Execute(null);

            Assert.Equal(1, _interaction.Restarts);
        }

        [Fact]
        public void Auth_Reload_TakesTheKeysShownAsTheNewBaseline()
        {
            InMemorySettingsStore store = Keys();
            ServiceAuthenticationSettingsViewModel vm = Auth(store);
            vm.TMDBAuthToken = "changed";
            Assert.True(vm.IsRestartRequired);

            store.With("TMDBAuthToken", "from-a-preset");
            vm.Reload();

            Assert.Equal("from-a-preset", vm.TMDBAuthToken);
            Assert.False(vm.IsRestartRequired);
            Assert.False(vm.RestartNowCommand.CanExecute(null));
        }

        [Fact]
        public void Auth_ShowAllKeys_IsOnlyAViewChoice_AndNothingIsSaved()
        {
            InMemorySettingsStore store = Keys();
            ServiceAuthenticationSettingsViewModel vm = Auth(store);

            vm.ShowAllKeys = true;

            Assert.True(vm.ShowAllKeys);
            Assert.Equal(0, store.SaveCount);
        }

        [Fact]
        public async Task Auth_TestingTMDB_ShowsTestingThenTheOutcome()
        {
            _tester.Gate = new TaskCompletionSource();
            _tester.Answer = (true, "Token accepted");
            ServiceAuthenticationSettingsViewModel vm = Auth(Keys());

            Task running = vm.TestTMDBCommand.ExecuteAsync(null);

            Assert.Equal("Testing...", vm.TMDBTestResult);
            Assert.Null(vm.TMDBTestSucceeded);
            Assert.False(vm.TestTMDBCommand.CanExecute(null)); // not twice at once

            _tester.Gate.SetResult();
            await running;

            Assert.Equal("Token accepted", vm.TMDBTestResult);
            Assert.True(vm.TMDBTestSucceeded);
            Assert.Equal(["TMDB:tmdb"], _tester.Calls);
        }

        [Fact]
        public async Task Auth_TestingTVDB_SendsTheKeyAndPin_AndReportsAFailure()
        {
            _tester.Answer = (false, "Bad pin");
            ServiceAuthenticationSettingsViewModel vm = Auth(Keys());

            await vm.TestTVDBCommand.ExecuteAsync(null);

            Assert.Equal("Bad pin", vm.TVDBTestResult);
            Assert.False(vm.TVDBTestSucceeded);
            Assert.Equal(["TVDB:tvdbkey/1234"], _tester.Calls);
        }

        [Fact]
        public async Task Auth_TestingOpenSubtitles_SendsTheUsernameAndPassword()
        {
            _tester.Answer = (true, "Signed in");
            ServiceAuthenticationSettingsViewModel vm = Auth(Keys());

            await vm.TestOpenSubtitlesCommand.ExecuteAsync(null);

            Assert.Equal("Signed in", vm.OpenSubtitlesTestResult);
            Assert.True(vm.OpenSubtitlesTestSucceeded);
            Assert.Equal(["OpenSubtitles:os-user/os-pass"], _tester.Calls);
        }

        [Fact]
        public void Auth_TheOpenSubtitlesPassword_IsSavedEncrypted_AndReadBackAsTyped()
        {
            InMemorySettingsStore store = Keys();
            ServiceAuthenticationSettingsViewModel vm = Auth(store);

            vm.OpenSubtitlesPassword = "a new password";

            string stored = (string)store["OpenSubtitlesPassword"]!;
            Assert.DoesNotContain("a new password", stored);
            Assert.Equal("a new password", vm.OpenSubtitlesPassword);
            Assert.Equal("a new password", SecretProtector.Unprotect(stored));
        }

        [Fact]
        public void Auth_ChangingOnlyThePassword_AsksForARestart_AndTypingTheOldOneAgainDoesNot()
        {
            ServiceAuthenticationSettingsViewModel vm = Auth(Keys());

            vm.OpenSubtitlesPassword = "different";
            Assert.True(vm.IsRestartRequired);

            vm.OpenSubtitlesPassword = "os-pass";
            Assert.False(vm.IsRestartRequired);
        }

        [Fact]
        public void Auth_SettingThePasswordToWhatItAlreadyIs_SavesNothing()
        {
            InMemorySettingsStore store = Keys();
            ServiceAuthenticationSettingsViewModel vm = Auth(store);

            vm.OpenSubtitlesPassword = "os-pass";

            Assert.Equal(0, store.SaveCount);
        }

        [Fact]
        public async Task Auth_ATestUsesWhatIsInTheBoxNow_NotWhatWasSavedWhenTheDialogOpened()
        {
            ServiceAuthenticationSettingsViewModel vm = Auth(Keys());
            vm.TMDBAuthToken = "just-typed";

            await vm.TestTMDBCommand.ExecuteAsync(null);

            Assert.Equal(["TMDB:just-typed"], _tester.Calls);
        }

        [Fact]
        public void Auth_TheSetupGuideLinks_OpenTheirOwnSection()
        {
            ServiceAuthenticationSettingsViewModel vm = Auth(Keys());

            vm.OpenTMDBGuideCommand.Execute(null);
            vm.OpenTVDBGuideCommand.Execute(null);
            vm.OpenOpenSubtitlesGuideCommand.Execute(null);
            vm.OpenOpenSubtitlesSignUpCommand.Execute(null);
            vm.OpenOpenSubtitlesSiteCommand.Execute(null);

            Assert.Equal(
                [
                    "https://mediascout.e2e4.co.uk/documentation/api-keys/#tmdb",
                    "https://mediascout.e2e4.co.uk/documentation/api-keys/#tvdb",
                    "https://mediascout.e2e4.co.uk/documentation/api-keys/#opensubtitles",
                    "https://www.opensubtitles.com/en/users/sign_up",
                    "https://www.opensubtitles.com",
                ],
                _interaction.UrlsOpened);
        }

        #endregion

        #region Presets

        private static Preset Named(string name, string description = "") => new() { Name = name, Description = description, FileName = name + ".json", Settings = new() { ["SilentMode"] = false } };

        private PresetsSettingsViewModel Presets(InMemorySettingsStore? store = null, Action? syncBackup = null) =>
            new(store ?? new InMemorySettingsStore(), _messenger, _interaction, _presets, syncBackup ?? (() => { }));

        private void WithPresets(params Preset[] presets) => _presets.Presets.AddRange(presets);

        [Fact]
        public void Presets_ListsThemAndSelectsTheFirst_ShowingItsDescription()
        {
            WithPresets(Named(PresetHelper.DefaultPresetName, "The default"), Named("Mine", "Mine!"));

            PresetsSettingsViewModel vm = Presets();

            Assert.Equal([PresetHelper.DefaultPresetName, "Mine"], vm.Presets.Select(p => p.Name));
            Assert.Equal(PresetHelper.DefaultPresetName, vm.SelectedPreset!.Name);
            Assert.Equal("The default", vm.Description);
        }

        [Fact]
        public void Presets_WithNone_HasNothingSelected()
        {
            PresetsSettingsViewModel vm = Presets();

            Assert.Null(vm.SelectedPreset);
            Assert.Equal(string.Empty, vm.Description);
            Assert.False(vm.DeleteCommand.CanExecute(null));
        }

        [Fact]
        public void Presets_ChoosingOne_ShowsItsDescription_AndTheBuiltInDefaultCannotBeDeleted()
        {
            WithPresets(Named(PresetHelper.DefaultPresetName), Named("Mine", "Mine!"));
            PresetsSettingsViewModel vm = Presets();
            ChangeLog changes = new(vm);
            Assert.False(vm.DeleteCommand.CanExecute(null));

            vm.SelectedPreset = vm.Presets[1];

            Assert.Equal("Mine!", vm.Description);
            Assert.True(changes.Saw(nameof(vm.Description)));
            Assert.True(vm.DeleteCommand.CanExecute(null));
        }

        [Fact]
        public void Presets_Load_AsksFirst_ThenAppliesSavesBacksUpAndAnnounces()
        {
            WithPresets(Named("Mine"));
            InMemorySettingsStore store = new();
            int backups = 0;
            PresetsSettingsViewModel vm = Presets(store, () => backups++);
            int loaded = 0;
            vm.PresetLoaded += (_, _) => loaded++;

            _interaction.ConfirmAnswer = false;
            vm.OpenCommand.Execute(null);
            Assert.Empty(_presets.Applied);
            Assert.Equal(0, loaded);

            _interaction.ConfirmAnswer = true;
            vm.OpenCommand.Execute(null);

            Assert.Contains("Opening \"Mine\"", _interaction.Questions[0]);
            Assert.Same(_presets.Presets[0].Settings, Assert.Single(_presets.Applied));
            Assert.Equal(1, store.SaveCount);
            Assert.Equal(1, backups);
            Assert.Equal(1, loaded);
        }

        [Fact]
        public void Presets_Load_WithNothingSelected_DoesNothing()
        {
            PresetsSettingsViewModel vm = Presets();

            vm.OpenCommand.Execute(null);

            Assert.Empty(_interaction.Questions);
            Assert.Empty(_presets.Applied);
        }

        [Fact]
        public void Presets_SaveAs_SavesTheCurrentSettingsUnderTheNameGiven_AndSelectsIt()
        {
            WithPresets(Named("Existing"));
            PresetsSettingsViewModel vm = Presets();
            _interaction.PresetNameAnswer = ("New one", "Does a thing");
            _presets.Captured = new() { ["ForceUpdate"] = true };

            vm.SaveAsCommand.Execute(null);

            Preset saved = Assert.Single(_presets.Saved);
            Assert.Equal("New one", saved.Name);
            Assert.Equal("Does a thing", saved.Description);
            Assert.Same(_presets.Captured, saved.Settings);
            Assert.Equal(["Existing.json"], _interaction.PresetNamePromptedWith.Single());
            Assert.Equal("New one", vm.SelectedPreset!.Name);
            Assert.Equal(2, vm.Presets.Count);
        }

        [Fact]
        public void Presets_Save_OverwritesTheCurrentPresetWithTheCurrentSettings_KeepingItsNameAndDescription()
        {
            WithPresets(Named("Mine", "My notes"));
            InMemorySettingsStore store = new();
            store.Set(PresetWorkflow.CurrentPresetSetting, "Mine.json");
            PresetsSettingsViewModel vm = Presets(store);
            _presets.Captured = new() { ["SilentMode"] = true };

            vm.SaveCommand.Execute(null);

            Preset saved = Assert.Single(_presets.Saved);
            Assert.Equal("Mine", saved.Name);
            Assert.Equal("My notes", saved.Description);
            Assert.Same(_presets.Captured, saved.Settings);
            Assert.Empty(_interaction.PresetNamePromptedWith);
            Assert.Contains("My notes", Assert.Single(_interaction.Questions)); // it said what it was replacing
            Preset only = Assert.Single(vm.Presets);
            Assert.Equal("Mine", vm.SelectedPreset!.Name);
            Assert.Same(_presets.Captured, only.Settings);
        }

        [Fact]
        public void Presets_Save_UsesTheCurrentPreset_NotWhicheverOneIsBeingBrowsed()
        {
            WithPresets(Named("Current"), Named("Browsed"));
            InMemorySettingsStore store = new();
            store.Set(PresetWorkflow.CurrentPresetSetting, "Current.json");
            PresetsSettingsViewModel vm = Presets(store);
            vm.SelectedPreset = vm.Presets.Single(p => p.Name == "Browsed");
            _presets.Captured = new() { ["SilentMode"] = true };

            vm.SaveCommand.Execute(null);

            Assert.Equal("Current", Assert.Single(_presets.Saved).Name);
        }

        [Fact]
        public void Presets_Header_NamesTheCurrentPreset_AndSaysWhenItHasBeenModified()
        {
            WithPresets(Named("Mine", "My notes"));
            InMemorySettingsStore store = new();
            store.Set(PresetWorkflow.CurrentPresetSetting, "Mine.json");
            _presets.Captured = new() { ["SilentMode"] = false };
            PresetsSettingsViewModel vm = Presets(store);

            Assert.Equal("Mine", vm.ActivePresetHeading);
            Assert.Equal("My notes", vm.ActivePresetDetail);

            _presets.Captured = new() { ["SilentMode"] = true };
            vm.RefreshStatus();

            Assert.Equal("Mine (modified)", vm.ActivePresetHeading);
            Assert.Contains("SilentMode", vm.ActivePresetDetail);
        }

        [Fact]
        public void Presets_Header_SaysWhenTheSettingsAreNotSavedAsAPreset()
        {
            WithPresets(Named("Mine"));

            Assert.Equal("Unsaved custom settings", Presets().ActivePresetHeading);
        }

        [Fact]
        public void Presets_Header_FollowsTheMessengerWhenTheActivePresetChanges()
        {
            WithPresets(Named("Mine"));
            _presets.Captured = new() { ["SilentMode"] = false };
            InMemorySettingsStore store = new();
            PresetsSettingsViewModel vm = new(store, _messenger, _interaction, _presets, () => { });
            store.Set(PresetWorkflow.CurrentPresetSetting, "Mine.json");
            List<string?> raised = [];
            vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

            _messenger.Send(new MediaScout.Messages.ActivePresetChangedMessage());

            Assert.Contains(nameof(PresetsSettingsViewModel.ActivePresetHeading), raised);
            Assert.Equal("Mine", vm.ActivePresetHeading);
        }

        [Theory]
        [InlineData("Default")]
        [InlineData("Organize + Artwork")]
        [InlineData("Full Automation")]
        public void Presets_Save_OnABuiltInPreset_AsksForANewNameInstead_AndLeavesTheBuiltInAlone(string builtIn)
        {
            WithPresets(Named(builtIn));
            PresetsSettingsViewModel vm = Presets();
            _interaction.PresetNameAnswer = ("My tweak", "Tuned");

            vm.SaveCommand.Execute(null);

            Assert.Single(_interaction.PresetNamePromptedWith);
            Preset saved = Assert.Single(_presets.Saved);
            Assert.Equal("My tweak", saved.Name);
            Assert.Equal(2, vm.Presets.Count);
            Assert.Equal(builtIn, vm.Presets.First(p => p.IsBuiltIn).Name);
            Assert.Equal("My tweak", vm.SelectedPreset!.Name);
        }

        [Fact]
        public void Presets_Save_OnABuiltInPreset_CancelledSavesNothing()
        {
            WithPresets(Named("Default"));
            PresetsSettingsViewModel vm = Presets();
            _interaction.PresetNameAnswer = null;

            vm.SaveCommand.Execute(null);

            Assert.Empty(_presets.Saved);
        }

        [Fact]
        public void Presets_Save_IsAlwaysAvailable_BecauseItActsOnTheCurrentPreset_OrMakesANewOne()
        {
            PresetsSettingsViewModel vm = Presets();

            Assert.True(vm.SaveCommand.CanExecute(null));
        }

        [Fact]
        public void APresetIsBuiltIn_OnlyWhenItIsDefaultOrAStockPreset()
        {
            Assert.True(Named("Default").IsBuiltIn);
            Assert.True(Named("organize + artwork").IsBuiltIn);
            Assert.False(Named("Mine").IsBuiltIn);
            Assert.Equal("Default (built-in)", Named("Default").DisplayLabel);
            Assert.Equal("Mine", Named("Mine").DisplayLabel);
        }

        [Fact]
        public void Presets_SaveAs_CancelledSavesNothing()
        {
            PresetsSettingsViewModel vm = Presets();
            _interaction.PresetNameAnswer = null;

            vm.SaveAsCommand.Execute(null);

            Assert.Empty(_presets.Saved);
        }

        [Fact]
        public void Presets_Delete_AsksFirst_ThenRemovesItAndSelectsTheFirstLeft()
        {
            WithPresets(Named(PresetHelper.DefaultPresetName), Named("Mine"));
            PresetsSettingsViewModel vm = Presets();
            vm.SelectedPreset = vm.Presets[1];

            _interaction.ConfirmAnswer = false;
            vm.DeleteCommand.Execute(null);
            Assert.Empty(_presets.Deleted);

            _interaction.ConfirmAnswer = true;
            vm.DeleteCommand.Execute(null);

            Assert.Equal(["Mine.json"], _presets.Deleted);
            Assert.Equal([PresetHelper.DefaultPresetName], vm.Presets.Select(p => p.Name));
            Assert.Equal(PresetHelper.DefaultPresetName, vm.SelectedPreset!.Name);
            Assert.Contains("Delete preset \"Mine\"", _interaction.Questions[0]);
        }

        [Fact]
        public void Presets_Delete_NeverRemovesTheBuiltInDefault()
        {
            WithPresets(Named(PresetHelper.DefaultPresetName));
            PresetsSettingsViewModel vm = Presets();

            vm.DeleteCommand.Execute(null);

            Assert.Empty(_presets.Deleted);
            Assert.Empty(_interaction.Questions);
        }

        [Fact]
        public void Presets_OpenFolder_OpensThePresetsFolder()
        {
            PresetsSettingsViewModel vm = Presets();

            vm.OpenFolderCommand.Execute(null);

            Assert.Equal(["PresetsFolder"], _interaction.FoldersOpened);
        }

        [Fact]
        public void Presets_RestoreBuiltIn_NamesThemInTheQuestion_AndOnlyRestoresOnYes()
        {
            WithPresets(Named("Mine"));
            PresetsSettingsViewModel vm = Presets();

            _interaction.ConfirmAnswer = false;
            vm.RestoreBuiltInPresetsCommand.Execute(null);
            Assert.Equal(0, _presets.Restored);
            Assert.Contains("(Default, Organize)", _interaction.Questions[0]);

            _interaction.ConfirmAnswer = true;
            _presets.Presets.Add(Named("Default"));
            vm.RestoreBuiltInPresetsCommand.Execute(null);

            Assert.Equal(1, _presets.Restored);
            Assert.Equal(2, vm.Presets.Count); // the list is read again
        }

        [Fact]
        public void Presets_Reload_ReadsTheListAgain_KeepingTheChosenOneSelected()
        {
            WithPresets(Named("A"), Named("B"));
            PresetsSettingsViewModel vm = Presets();
            vm.SelectedPreset = vm.Presets[1];

            _presets.Presets.Add(Named("C"));
            vm.Reload();

            Assert.Equal(3, vm.Presets.Count);
            Assert.Equal("B", vm.SelectedPreset!.Name);
        }

        #endregion

        #region The dialog

        [Fact]
        public void Dialog_ALoadedPreset_ShowsOnEveryPanel_AndTellsTheMainWindow()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("StartMaximised", false).With("ForceUpdate", false);
            WithPresets(Named("Mine"));
            SettingsDialogViewModel dialog = new(store, _messenger, _host, _interaction, _tester, _presets, () => { });
            ChangeLog general = new(dialog.General);
            ChangeLog movies = new(dialog.Movies);
            store.With("StartMaximised", true); // what the preset did to the live settings

            dialog.Presets.OpenCommand.Execute(null);

            Assert.True(dialog.General.StartMaximised);
            Assert.Contains(string.Empty, general.Names);
            Assert.Contains(string.Empty, movies.Names);
            Assert.Equal(1, _host.StateInitialised);
            Assert.Equal(1, _host.DisplaySettingsApplied); // the preset's font size and dock mode take effect straight away
        }

        [Fact]
        public void Dialog_HasEveryPanel()
        {
            SettingsDialogViewModel dialog = new(new InMemorySettingsStore(), _messenger, _host, _interaction, _tester, _presets, () => { });

            Assert.Equal(10, dialog.Panels.Count);
            Assert.Equal(10, dialog.Panels.Distinct().Count());
        }

        #endregion
    }
}
