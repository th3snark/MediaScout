using System.Collections.Generic;
using System.Linq;
using MediaScout.Helpers;
using MediaScout.Models;
using MediaScout.Tests.Support;
using MediaScout.ViewModels.Dialogs;
using MediaScout.ViewModels.Settings;
using Xunit;

namespace MediaScout.Tests
{
    // File > Open / Save / Save As and the Presets tab share one PresetWorkflow, which remembers the preset last opened or saved.
    public class PresetWorkflowTests
    {
        private readonly InMemorySettingsStore _store = new();
        private readonly FakeSettingsInteraction _interaction = new();
        private readonly FakePresetService _presets = new();
        private int _backups;

        private static Preset Named(string name, string description = "") => new() { Name = name, Description = description, FileName = name + ".json", Settings = new() { ["SilentMode"] = false } };

        private PresetWorkflow Workflow() => new(_store, _interaction, _presets, () => _backups++);

        // Named() presets hold SilentMode false; the fake's captured live settings say true, so a preset made by Named()
        // reads as "changed since it was saved" until the live settings are made to match.
        private void LiveSettingsMatch(Preset preset) => _presets.Captured = preset.Settings.ToDictionary(kv => kv.Key, kv => kv.Value);

        [Fact]
        public void Current_IsNothingUntilAPresetIsOpenedOrSaved()
        {
            _presets.Presets.Add(Named("Mine"));

            Assert.Null(Workflow().Current);
        }

        [Fact]
        public void Open_Declined_ChangesNothing()
        {
            Preset mine = Named("Mine");
            _presets.Presets.Add(mine);
            _interaction.ConfirmAnswer = false;
            PresetWorkflow workflow = Workflow();
            int opened = 0;
            workflow.PresetOpened += (_, _) => opened++;

            Assert.False(workflow.Open(mine));

            Assert.Empty(_presets.Applied);
            Assert.Equal(0, opened);
            Assert.Null(workflow.Current);
            Assert.Equal(0, _backups);
        }

        [Fact]
        public void Open_Confirmed_AppliesSavesBacksUpAnnouncesAndBecomesTheCurrentPreset()
        {
            Preset mine = Named("Mine");
            _presets.Presets.Add(mine);
            PresetWorkflow workflow = Workflow();
            int opened = 0;
            workflow.PresetOpened += (_, _) => opened++;

            Assert.True(workflow.Open(mine));

            Assert.Same(mine.Settings, Assert.Single(_presets.Applied));
            Assert.Equal(1, _store.SaveCount);
            Assert.Equal(1, _backups);
            Assert.Equal(1, opened);
            Assert.Equal("Mine", workflow.Current!.Name);
            Assert.Equal("Mine.json", _store[PresetWorkflow.CurrentPresetSetting]);
        }

        [Fact]
        public void Current_IsNothingAgainWhenItsFileIsGone()
        {
            _store.Set(PresetWorkflow.CurrentPresetSetting, "Gone.json");

            Assert.Null(Workflow().Current);
        }

        [Fact]
        public void Save_OnACustomPreset_SaysWhichPresetAndWhatChanged_ThenOverwritesIt_KeepingNameAndDescription()
        {
            Preset mine = Named("Mine", "My notes");
            _presets.Presets.Add(mine);
            _presets.Captured = new() { ["SilentMode"] = true };

            Preset? saved = Workflow().Save(mine);

            string question = Assert.Single(_interaction.Questions);
            Assert.Contains("Mine", question);
            Assert.Contains("My notes", question);
            Assert.Contains("SilentMode", question);
            Assert.Equal("Mine", saved!.Name);
            Assert.Equal("My notes", saved.Description);
            Assert.Same(_presets.Captured, saved.Settings);
            Assert.Empty(_interaction.PresetNamePromptedWith);
            Assert.Equal("Mine.json", _store[PresetWorkflow.CurrentPresetSetting]);
        }

        [Fact]
        public void Save_OnACustomPreset_Declined_ChangesNothing()
        {
            Preset mine = Named("Mine");
            _presets.Presets.Add(mine);
            _interaction.ConfirmAnswer = false;

            Assert.Null(Workflow().Save(mine));

            Assert.Empty(_presets.Saved);
        }

        [Fact]
        public void Save_WithDontAskAgainTicked_SavesAndTurnsTheQuestionOff_SoTheNextSaveDoesNotAsk()
        {
            Preset mine = Named("Mine");
            _presets.Presets.Add(mine);
            _interaction.DontAskAgainAnswer = true;
            PresetWorkflow workflow = Workflow();

            Assert.NotNull(workflow.Save(mine));
            Assert.Single(_interaction.Questions);
            Assert.Equal(false, _store[PresetWorkflow.ConfirmSaveSetting]);

            Assert.NotNull(workflow.Save(mine));
            Assert.Single(_interaction.Questions); // not asked a second time
            Assert.Equal(2, _presets.Saved.Count);
        }

        [Fact]
        public void Save_Declined_WithDontAskAgainTicked_KeepsAsking()
        {
            Preset mine = Named("Mine");
            _presets.Presets.Add(mine);
            _interaction.ConfirmAnswer = false;
            _interaction.DontAskAgainAnswer = true;

            Assert.Null(Workflow().Save(mine));

            Assert.Empty(_presets.Saved);
            Assert.Null(_store[PresetWorkflow.ConfirmSaveSetting]);
        }

        [Fact]
        public void Save_WithTheQuestionTurnedOff_StillSaysWhenThereIsNothingToSave()
        {
            Preset mine = Named("Mine");
            _presets.Presets.Add(mine);
            _store.Set(PresetWorkflow.ConfirmSaveSetting, false);
            LiveSettingsMatch(mine);

            Assert.Same(mine, Workflow().Save(mine));

            Assert.Empty(_presets.Saved);
            Assert.Empty(_interaction.Questions);
            Assert.Single(_interaction.Informed);
        }

        [Fact]
        public void ThePresetsTab_ShowsTheQuestionTurnedOff_AfterASaveWithDontAskAgain_AndCanTurnItBackOn()
        {
            _presets.Presets.Add(Named("Mine"));
            _store.Set(PresetWorkflow.CurrentPresetSetting, "Mine.json");
            _interaction.DontAskAgainAnswer = true;
            PresetsSettingsViewModel vm = new(_store, new CommunityToolkit.Mvvm.Messaging.WeakReferenceMessenger(), _interaction, _presets, () => { });
            List<string?> changed = [];
            vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
            Assert.True(vm.ConfirmPresetSave);

            vm.SaveCommand.Execute(null);

            Assert.False(vm.ConfirmPresetSave);
            Assert.Contains(nameof(PresetsSettingsViewModel.ConfirmPresetSave), changed);

            vm.ConfirmPresetSave = true;
            Assert.Equal(true, _store[PresetWorkflow.ConfirmSaveSetting]);
        }

        [Fact]
        public void Save_OnACustomPreset_WithNothingChanged_SaysSoAndSavesNothing()
        {
            Preset mine = Named("Mine");
            _presets.Presets.Add(mine);
            LiveSettingsMatch(mine);

            Assert.Same(mine, Workflow().Save(mine));

            Assert.Empty(_presets.Saved);
            Assert.Empty(_interaction.Questions);
            Assert.Contains("Mine", Assert.Single(_interaction.Informed));
        }

        [Theory]
        [InlineData("Default")]
        [InlineData("Organize + Artwork")]
        public void Save_OnABuiltInPreset_IsASaveAs_OfferingACopyWithItsDescription_AndSayingWhy(string builtIn)
        {
            _presets.Presets.Add(Named(builtIn, "The stock one"));
            _interaction.PresetNameAnswer = ("Tweaked", "Mine now");

            Preset? saved = Workflow().Save(_presets.Presets[0]);

            Assert.Equal("Tweaked", saved!.Name);
            Assert.Equal(($"{builtIn} (copy)", "The stock one"), _interaction.PresetNameStartedWith.Single());
            Assert.Contains("built in", _interaction.PresetNameNotes.Single());
            Assert.Equal("Tweaked.json", _store[PresetWorkflow.CurrentPresetSetting]);
            Assert.Equal(builtIn, _presets.Presets.First().Name);
        }

        [Fact]
        public void Save_WithNoCurrentPreset_IsASaveAs_OfferingAStartingNameAndSayingWhy()
        {
            _interaction.PresetNameAnswer = ("First", "");

            Preset? saved = Workflow().Save(null);

            Assert.Equal("First", saved!.Name);
            Assert.Equal(("My Settings", ""), _interaction.PresetNameStartedWith.Single());
            Assert.Contains("not saved as a preset", _interaction.PresetNameNotes.Single());
        }

        [Fact]
        public void SaveAs_WithNoCurrentPreset_NumbersTheStartingNameWhenItIsTaken()
        {
            // Real preset files turn spaces into underscores (PresetHelper.SanitizeToFileName); the fake names them after the preset.
            _presets.Presets.Add(new Preset { Name = "My Settings", FileName = "My_Settings.json" });
            _interaction.PresetNameAnswer = null;

            Workflow().SaveAs(null);

            Assert.Equal("My Settings 2", _interaction.PresetNameStartedWith.Single().Name);
        }

        [Fact]
        public void SaveAs_OnACustomPreset_StartsWithItsNameAndDescription_SoTheyCanBeEdited()
        {
            Preset mine = Named("Mine", "My notes");
            _presets.Presets.Add(mine);
            _interaction.PresetNameAnswer = ("Mine", "Better notes");

            Preset? saved = Workflow().SaveAs(mine);

            Assert.Equal(("Mine", "My notes"), _interaction.PresetNameStartedWith.Single());
            Assert.Equal("Better notes", saved!.Description);
            Assert.Equal("Mine", saved.Name);
        }

        [Fact]
        public void SaveAs_Cancelled_SavesNothing_AndKeepsTheCurrentPreset()
        {
            Preset mine = Named("Mine");
            _presets.Presets.Add(mine);
            PresetWorkflow workflow = Workflow();
            workflow.Open(mine);
            _interaction.PresetNameAnswer = null;

            Assert.Null(workflow.SaveAs(mine));

            Assert.Empty(_presets.Saved);
            Assert.Equal("Mine", workflow.Current!.Name);
        }

        [Fact]
        public void ChooseAndOpen_ShowsThePresetsWithTheCurrentOne_ThenOpensTheChoice()
        {
            Preset a = Named("A");
            Preset b = Named("B");
            _presets.Presets.AddRange([a, b]);
            PresetWorkflow workflow = Workflow();
            workflow.Open(a);
            _interaction.PresetChoiceAnswer = b;

            Assert.True(workflow.ChooseAndOpen());

            Assert.Equal(2, _interaction.PresetChoicesShown.Single().Presets.Count);
            Assert.Same(a, _interaction.PresetChoicesShown.Single().Current);
            Assert.Equal("B", workflow.Current!.Name);
        }

        [Fact]
        public void ChooseAndOpen_Cancelled_OpensNothing()
        {
            _presets.Presets.Add(Named("A"));
            _interaction.PresetChoiceAnswer = null;

            Assert.False(Workflow().ChooseAndOpen());

            Assert.Empty(_presets.Applied);
            Assert.Empty(_interaction.Questions);
        }

        [Fact]
        public void Current_IsABuiltInPresetTheSettingsExactlyMatch_WhenNoneIsRemembered()
        {
            Preset standard = Named("Default", "The default");
            _presets.Presets.AddRange([Named("Mine"), standard]);
            LiveSettingsMatch(standard);

            PresetWorkflow workflow = Workflow();

            Assert.Same(standard, workflow.Current);
            Assert.False(workflow.Status.IsModified);
        }

        [Fact]
        public void Current_IsNothing_WhenTheSettingsMatchNoBuiltInPreset()
        {
            _presets.Presets.Add(Named("Default"));

            PresetWorkflow workflow = Workflow();

            Assert.Null(workflow.Current);
            Assert.Null(workflow.Status.Preset);
            Assert.False(workflow.Status.IsModified);
        }

        [Fact]
        public void Status_ListsWhatChangedSinceThePresetWasOpened_AndIgnoresSettingsTheFileNeverHad()
        {
            Preset mine = Named("Mine");
            _presets.Presets.Add(mine);
            _store.Set(PresetWorkflow.CurrentPresetSetting, "Mine.json");
            _presets.Captured = new() { ["SilentMode"] = true, ["ForceUpdate"] = true };

            PresetStatus status = Workflow().Status;

            Assert.True(status.IsModified);
            Assert.Equal(["SilentMode"], status.ChangedSettings);
        }

        [Fact]
        public void Status_ReadsSettingsBackFromAPresetFile_WithoutFalseChanges()
        {
            // A preset read from disk holds JSON values, a live setting a plain bool/string/int: the same value must compare equal.
            Preset fromFile = new()
            {
                Name = "Mine",
                FileName = "Mine.json",
                Settings = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(
                    "{\"SilentMode\":true,\"MovieFolderNameFormat\":\"{0} ({1})\",\"SeasonNumZeroPadding\":2}")!,
            };
            _presets.Presets.Add(fromFile);
            _store.Set(PresetWorkflow.CurrentPresetSetting, "Mine.json");
            _presets.Captured = new() { ["SilentMode"] = true, ["MovieFolderNameFormat"] = "{0} ({1})", ["SeasonNumZeroPadding"] = 2 };

            Assert.False(Workflow().Status.IsModified);
        }

        [Fact]
        public void Open_WithChangesMadeSinceTheCurrentPresetWasSaved_OffersToSaveThemFirst()
        {
            Preset a = Named("A");
            Preset b = Named("B");
            _presets.Presets.AddRange([a, b]);
            _store.Set(PresetWorkflow.CurrentPresetSetting, "A.json");
            _presets.Captured = new() { ["SilentMode"] = true };
            _interaction.UnsavedChangesAnswer = UnsavedChangesChoice.Save;
            PresetWorkflow workflow = Workflow();

            Assert.True(workflow.Open(b));

            (string presetName, IReadOnlyList<string> changed, string action) = Assert.Single(_interaction.UnsavedChangesAsked);
            Assert.Equal("A", presetName);
            Assert.Equal(["SilentMode"], changed);
            Assert.Contains("\"B\"", action);
            Assert.Equal("A", Assert.Single(_presets.Saved).Name); // saved without asking a second time
            Assert.Empty(_interaction.Questions);
            Assert.Equal("B", workflow.Current!.Name);
        }

        [Fact]
        public void Open_WithChangesMade_DiscardingThemOpensAnyway_AndCancelStaysPut()
        {
            Preset a = Named("A");
            Preset b = Named("B");
            _presets.Presets.AddRange([a, b]);
            _store.Set(PresetWorkflow.CurrentPresetSetting, "A.json");
            _presets.Captured = new() { ["SilentMode"] = true };
            PresetWorkflow workflow = Workflow();

            _interaction.UnsavedChangesAnswer = UnsavedChangesChoice.Cancel;
            Assert.False(workflow.Open(b));
            Assert.Empty(_presets.Applied);
            Assert.Equal("A", workflow.Current!.Name);

            _interaction.UnsavedChangesAnswer = UnsavedChangesChoice.Discard;
            Assert.True(workflow.Open(b));
            Assert.Empty(_presets.Saved);
            Assert.Equal("B", workflow.Current!.Name);
        }

        [Fact]
        public void Open_WithNothingChanged_DoesNotAskAnything()
        {
            Preset a = Named("A");
            Preset b = Named("B");
            _presets.Presets.AddRange([a, b]);
            _store.Set(PresetWorkflow.CurrentPresetSetting, "A.json");
            LiveSettingsMatch(a);

            Assert.True(Workflow().Open(b));

            Assert.Empty(_interaction.UnsavedChangesAsked);
            Assert.Empty(_interaction.Questions);
        }

        [Fact]
        public void Open_WhenTheSettingsAreNotAPreset_WarnsThatTheyAreReplaced()
        {
            Preset b = Named("B", "Beta");
            _presets.Presets.Add(b);

            Assert.True(Workflow().Open(b));

            string question = Assert.Single(_interaction.Questions);
            Assert.Contains("\"B\"", question);
            Assert.Contains("Beta", question);
            Assert.Contains("not saved as a preset", question);
        }

        [Fact]
        public void OpeningAndSaving_TellTheMessengerTheActivePresetChanged()
        {
            Preset mine = Named("Mine");
            _presets.Presets.Add(mine);
            CommunityToolkit.Mvvm.Messaging.IMessenger messenger = new CommunityToolkit.Mvvm.Messaging.WeakReferenceMessenger();
            int told = 0;
            object recipient = new();
            CommunityToolkit.Mvvm.Messaging.IMessengerExtensions.Register<object, MediaScout.Messages.ActivePresetChangedMessage>(messenger, recipient, (_, _) => told++);
            PresetWorkflow workflow = new(_store, _interaction, _presets, () => { }, messenger);

            workflow.Open(mine);
            _interaction.PresetNameAnswer = ("Other", "");
            workflow.SaveAs(mine);

            Assert.Equal(2, told);
        }

        [Fact]
        public void ThePresetsTab_StartsOnTheCurrentPreset()
        {
            _presets.Presets.AddRange([Named("A"), Named("B")]);
            _store.Set(PresetWorkflow.CurrentPresetSetting, "B.json");

            PresetsSettingsViewModel vm = new(_store, new CommunityToolkit.Mvvm.Messaging.WeakReferenceMessenger(), _interaction, _presets, () => { });

            Assert.Equal("B", vm.SelectedPreset!.Name);
        }

        [Fact]
        public void OpenPreset_ShowsTheCurrentOneFirst_AndOpensOnlyWhenAskedTo()
        {
            Preset a = Named("A", "Alpha");
            Preset b = Named("B", "Beta");
            OpenPresetViewModel vm = new([a, b], b);
            List<bool?> closed = [];
            vm.CloseRequested += closed.Add;

            Assert.Same(b, vm.SelectedPreset);
            Assert.Equal("Beta", vm.Description);
            Assert.Null(vm.ChosenPreset);

            vm.SelectedPreset = a;
            vm.OpenCommand.Execute(null);

            Assert.Same(a, vm.ChosenPreset);
            Assert.Equal([true], closed);
        }

        [Fact]
        public void OpenPreset_StartsOnTheCurrentOne_EvenWhenItWasReadFromDiskSeparately()
        {
            // The real service reads the files again for each list, so the current preset is never the same object as the list's.
            Preset a = Named("A");
            Preset b = Named("B");
            OpenPresetViewModel vm = new([a, b], Named("B"));

            Assert.Same(b, vm.SelectedPreset);
        }

        [Fact]
        public void OpenPreset_WithNoPresets_CannotOpen()
        {
            OpenPresetViewModel vm = new([], null);

            Assert.False(vm.OpenCommand.CanExecute(null));
        }

        [Theory]
        [InlineData("Default")]
        [InlineData("full automation")]
        [InlineData("  Organize + Artwork ")]
        public void EveryBuiltInName_IsReserved(string name)
        {
            Assert.True(PresetHelper.IsReservedName(name));
            Assert.False(PresetHelper.IsReservedName("My own"));
        }

        [Fact]
        public void SavePresetAs_StartsWithTheNameAndDescriptionGiven()
        {
            SavePresetAsViewModel vm = new([], _ => true, "Mine", "My notes");

            Assert.Equal("Mine", vm.Name);
            Assert.Equal("My notes", vm.Description);
        }
    }
}
