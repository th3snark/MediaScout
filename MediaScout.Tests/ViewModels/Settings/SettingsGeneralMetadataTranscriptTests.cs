using System.Collections.Generic;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Enums;
using MediaScout.Helpers;
using MediaScout.Messages;
using MediaScout.Tests.Support;
using MediaScout.ViewModels.Settings;
using Xunit;

namespace MediaScout.Tests
{
    // The General, Metadata and Transcript panels of the Settings dialog, driven through their view models with settings held in memory.
    public class SettingsGeneralMetadataTranscriptTests
    {
        private readonly WeakReferenceMessenger _messenger = new();
        private readonly FakeSettingsHost _host = new();
        private readonly FakeSettingsInteraction _interaction = new();

        private GeneralSettingsViewModel General(InMemorySettingsStore store) => new(store, _messenger, _host, _interaction);

        #region General

        [Fact]
        public void General_ShowsWhatIsSaved()
        {
            InMemorySettingsStore store = new InMemorySettingsStore()
                .With("Language", 3).With("AllowedFileTypes", "mkv;mp4").With("FileNameReplaceChar", FileSystemHelper.EncodeFilenameReplaceChar("_"))
                .With("StartTab", "TVSeries").With("StartMaximised", true).With("AppFontSize", 16.0)
                .With("OverWriteFiles", true).With("SilentMode", false).With("CheckForUpdatesOnStartup", true);

            GeneralSettingsViewModel vm = General(store);

            Assert.Equal(3, vm.Language);
            Assert.Equal("mkv;mp4", vm.AllowedFileTypes);
            Assert.Equal("_", vm.FileNameReplaceChar);
            Assert.Equal("(Low Line)", vm.FileNameReplaceCharName);
            Assert.Equal("TVSeries", vm.StartTab);
            Assert.True(vm.StartMaximised);
            Assert.Equal(16.0, vm.AppFontSize);
            Assert.True(vm.OverWriteFiles);
            Assert.False(vm.SilentMode);
            Assert.True(vm.CheckForUpdatesOnStartup);
        }

        [Fact]
        public void General_TickBoxesSaveAtOnce_AndOnlyWhenTheyChange()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("StartMaximised", false).With("CheckForUpdatesOnStartup", false).With("OverWriteFiles", false);
            GeneralSettingsViewModel vm = General(store);
            ChangeLog changes = new(vm);

            vm.StartMaximised = true;
            vm.CheckForUpdatesOnStartup = true;
            vm.OverWriteFiles = true;

            Assert.Equal(true, store["StartMaximised"]);
            Assert.Equal(true, store["CheckForUpdatesOnStartup"]);
            Assert.Equal(true, store["OverWriteFiles"]);
            Assert.Equal(3, store.SaveCount);
            Assert.True(changes.Saw(nameof(vm.StartMaximised)));

            vm.StartMaximised = true; // the value it already has
            Assert.Equal(3, store.SaveCount);
        }

        [Fact]
        public void General_Language_SavesTheChosenIndex()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("Language", 0);
            GeneralSettingsViewModel vm = General(store);

            vm.Language = 7;

            Assert.Equal(7, store["Language"]);
        }

        [Fact]
        public void General_StartTab_SavesAChoice_ButIgnoresTheEmptyValueAComboBoxWritesWhenItHasNoSelection()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("StartTab", "Movies");
            GeneralSettingsViewModel vm = General(store);

            vm.StartTab = "TVSeries";
            vm.StartTab = null!;
            vm.StartTab = string.Empty;

            Assert.Equal("TVSeries", store["StartTab"]);
        }

        [Fact]
        public void General_FontSize_SavesAndAppliesToTheRunningSessionOnlyWhenItChanges()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("AppFontSize", 14.0);
            GeneralSettingsViewModel vm = General(store);

            vm.AppFontSize = 18.0;
            vm.AppFontSize = 18.0;
            vm.AppFontSize = 0.0; // what a drop-down writes when nothing matches
            vm.AppFontSize = -3.0;

            Assert.Equal(18.0, store["AppFontSize"]);
            Assert.Equal([18.0], _host.FontSizes);
        }

        [Fact]
        public void General_SilentMode_AlsoSetsOverwriteFiles_AndTellsTheOtherPanels()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("SilentMode", false).With("OverWriteFiles", false);
            GeneralSettingsViewModel vm = General(store);
            List<bool> announced = [];
            vm.SilentModeChanged += (_, on) => announced.Add(on);
            ChangeLog changes = new(vm);

            vm.SilentMode = true;

            Assert.Equal(true, store["SilentMode"]);
            Assert.Equal(true, store["OverWriteFiles"]);
            Assert.True(vm.OverWriteFiles);
            Assert.True(changes.Saw(nameof(vm.OverWriteFiles)));

            vm.SilentMode = false;

            Assert.Equal(false, store["OverWriteFiles"]);
            Assert.Equal([true, false], announced);
        }

        [Fact]
        public void General_SilentMode_SetToTheValueItHas_DoesNothing()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("SilentMode", true).With("OverWriteFiles", false);
            GeneralSettingsViewModel vm = General(store);
            List<bool> announced = [];
            vm.SilentModeChanged += (_, on) => announced.Add(on);

            vm.SilentMode = true;

            Assert.Empty(announced);
            Assert.Equal(false, store["OverWriteFiles"]); // not dragged along unless the mode really changed
        }

        // "Add Common Types" adds what the list lacks, keeps the user's own entries in their order, and saves at once.
        [Fact]
        public void General_AddCommonFileTypes_AddsWhatIsMissing_KeepsTheRest_AndSaves()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("AllowedFileTypes", ".MKV;.flac.mkv;.avi");
            MessageLog<AllowedFileTypesChangedMessage> log = MessageLog<AllowedFileTypesChangedMessage>.Watch(_messenger);
            GeneralSettingsViewModel vm = General(store);

            vm.AddCommonFileTypesCommand.Execute(null);

            string saved = (string)store["AllowedFileTypes"]!;
            Assert.StartsWith(".MKV;.flac.mkv;.avi;", saved);
            Assert.Equal(AllowedFileTypes.Parse(AllowedFileTypes.Common).Length + 1, AllowedFileTypes.Parse(saved).Length); // .mkv and .avi not repeated
            Assert.Contains(".m4v", AllowedFileTypes.Parse(saved));
            Assert.False(vm.HasPendingEdits);
            Assert.Single(log.Messages);

            vm.AddCommonFileTypesCommand.Execute(null);
            Assert.Equal(saved, store["AllowedFileTypes"]); // nothing more to add
        }

        [Fact]
        public void General_AllowedFileTypes_IsHeldWhileTypedAndSavedOnCommit_AndAnnouncedOnce()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("AllowedFileTypes", "mkv");
            MessageLog<AllowedFileTypesChangedMessage> log = MessageLog<AllowedFileTypesChangedMessage>.Watch(_messenger);
            GeneralSettingsViewModel vm = General(store);

            vm.AllowedFileTypes = "mkv;avi";

            Assert.Equal("mkv;avi", vm.AllowedFileTypes);
            Assert.Equal("mkv", store["AllowedFileTypes"]); // nothing is written while typing
            Assert.Equal(0, store.SaveCount);
            Assert.True(vm.HasPendingEdits);

            vm.CommitPending();

            Assert.Equal("mkv;avi", store["AllowedFileTypes"]);
            Assert.False(vm.HasPendingEdits);
            Assert.Equal("mkv;avi", log.Single().AllowedFileTypes);

            vm.AllowedFileTypes = "mkv;avi";
            vm.CommitPending();
            Assert.Equal(1, log.Count);
        }

        [Fact]
        public void General_AnEditThatIsTypedBackToTheSavedValue_IsNotPending()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("AllowedFileTypes", "mkv");
            GeneralSettingsViewModel vm = General(store);

            vm.AllowedFileTypes = "mkv;mp4";
            vm.AllowedFileTypes = "mkv";
            vm.CommitPending();

            Assert.Equal(0, store.SaveCount);
        }

        [Fact]
        public void General_Reload_DropsAnEditThatWasNeverSaved()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("AllowedFileTypes", "mkv");
            GeneralSettingsViewModel vm = General(store);
            ChangeLog changes = new(vm);
            vm.AllowedFileTypes = "mkv;mp4";

            vm.Reload();

            Assert.Equal("mkv", vm.AllowedFileTypes);
            Assert.False(vm.HasPendingEdits);
            Assert.Contains(string.Empty, changes.Names); // every binding re-reads
        }

        [Fact]
        public void General_ReplaceCharacter_IsStoredEncoded_AndItsNameFollowsWhatIsTyped()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("FileNameReplaceChar", FileSystemHelper.EncodeFilenameReplaceChar("."));
            GeneralSettingsViewModel vm = General(store);
            ChangeLog changes = new(vm);

            vm.FileNameReplaceChar = " ";

            Assert.Equal("(Space)", vm.FileNameReplaceCharName);
            Assert.True(changes.Saw(nameof(vm.FileNameReplaceCharName)));
            Assert.Equal(FileSystemHelper.EncodeFilenameReplaceChar("."), store["FileNameReplaceChar"]);

            vm.CommitPending();

            Assert.Equal(FileSystemHelper.EncodeFilenameReplaceChar(" "), store["FileNameReplaceChar"]);
            Assert.Equal(" ", vm.FileNameReplaceChar);
        }

        [Theory]
        [InlineData(" ", "(Space)")]
        [InlineData("\t", "(Tab)")]
        [InlineData(" ", "(No-Break Space)")]
        [InlineData("!", "(Exclamation Mark)")]
        [InlineData("\"", "(Quotation Mark)")]
        [InlineData("'", "(Apostrophe)")]
        [InlineData("\\", "(Reverse Solidus)")]
        [InlineData("_", "(Low Line)")]
        [InlineData("~", "(Tilde)")]
        [InlineData("A", "(Latin Capital Letter A)")]
        [InlineData("z", "(Latin Small Letter Z)")]
        [InlineData("0", "(Digit Zero)")]
        [InlineData("9", "(Digit Nine)")]
        [InlineData("-", "(Hyphen-Minus)")]
        [InlineData("ü", "")]
        [InlineData("", "")]
        public void General_DisplayNameOf_NamesTheCharacter(string typed, string expected) =>
            Assert.Equal(expected, GeneralSettingsViewModel.DisplayNameOf(typed));

        [Fact]
        public void General_DisplayNameOf_NamesEveryPrintableAsciiSymbol()
        {
            for (char c = '!'; c <= '~'; c++)
            {
                Assert.NotEmpty(GeneralSettingsViewModel.DisplayNameOf(c.ToString()));
            }
        }

        [Fact]
        public void General_Reset_AsksFirst_AndOnlyAnnouncesAfterYes()
        {
            GeneralSettingsViewModel vm = General(new InMemorySettingsStore());
            int resets = 0;
            vm.ResetRequested += (_, _) => resets++;

            _interaction.ConfirmAnswer = false;
            vm.ResetCommand.Execute(null);
            Assert.Equal(0, resets);

            _interaction.ConfirmAnswer = true;
            vm.ResetCommand.Execute(null);
            Assert.Equal(1, resets);
            Assert.Equal(2, _interaction.Questions.Count);
            Assert.Contains("reset all settings", _interaction.Questions[0]);
        }

        #endregion

        #region Metadata

        private MetadataSettingsViewModel Metadata(InMemorySettingsStore store) => new(store, _messenger);

        [Fact]
        public void Metadata_ShowsWhatIsSaved()
        {
            InMemorySettingsStore store = new InMemorySettingsStore()
                .With("SearchTermFilters", "720p|1080p").With("ForceUpdate", true).With("AutoSelectMovieTitle", true).With("AutoSelectTVShowTitle", false)
                .With("ForceEnterSearchTerm", true).With("SaveXBMCMeta", true).With("SaveMyMoviesMeta", false);

            MetadataSettingsViewModel vm = Metadata(store);

            Assert.Equal("720p|1080p", vm.SearchTermFilters);
            Assert.True(vm.ForceUpdate);
            Assert.True(vm.AutoSelectMovieTitle);
            Assert.False(vm.AutoSelectTVShowTitle);
            Assert.True(vm.ForceEnterSearchTerm);
            Assert.True(vm.SaveXBMCMeta);
            Assert.False(vm.SaveMyMoviesMeta);
        }

        [Fact]
        public void Metadata_SearchTermFilters_AreSavedOnCommit()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("SearchTermFilters", "a");
            MetadataSettingsViewModel vm = Metadata(store);

            vm.SearchTermFilters = "a|b";
            Assert.Equal("a", store["SearchTermFilters"]);
            vm.CommitPending();

            Assert.Equal("a|b", store["SearchTermFilters"]);
        }

        [Fact]
        public void Metadata_TickBoxesSave()
        {
            InMemorySettingsStore store = new();
            MetadataSettingsViewModel vm = Metadata(store);

            vm.ForceUpdate = true;
            vm.AutoSelectMovieTitle = true;
            vm.AutoSelectTVShowTitle = true;
            vm.ForceEnterSearchTerm = true;

            Assert.Equal(true, store["ForceUpdate"]);
            Assert.Equal(true, store["AutoSelectMovieTitle"]);
            Assert.Equal(true, store["AutoSelectTVShowTitle"]);
            Assert.Equal(true, store["ForceEnterSearchTerm"]);
        }

        [Fact]
        public void Metadata_ChangingAMetadataFormat_TellsTheRestOfTheAppOncePerChange()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("SaveXBMCMeta", false).With("SaveMyMoviesMeta", false);
            MessageLog<SaveFormatSettingsChangedMessage> log = MessageLog<SaveFormatSettingsChangedMessage>.Watch(_messenger);
            MetadataSettingsViewModel vm = Metadata(store);

            vm.SaveXBMCMeta = true;
            vm.SaveXBMCMeta = true;
            vm.SaveMyMoviesMeta = true;

            Assert.Equal(2, log.Count);
            Assert.Equal(true, store["SaveXBMCMeta"]);
            Assert.Equal(true, store["SaveMyMoviesMeta"]);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Metadata_SilentModeCascade_SetsTheTitleChoicesAndTheSearchPromptToMatch(bool silent)
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("AutoSelectMovieTitle", !silent).With("AutoSelectTVShowTitle", !silent).With("ForceEnterSearchTerm", silent);
            MetadataSettingsViewModel vm = Metadata(store);

            vm.ApplySilentModeCascade(silent);

            Assert.Equal(silent, store["AutoSelectMovieTitle"]);
            Assert.Equal(silent, store["AutoSelectTVShowTitle"]);
            Assert.Equal(!silent, store["ForceEnterSearchTerm"]);
        }

        #endregion

        #region Transcript

        private TranscriptSettingsViewModel Transcript(InMemorySettingsStore store) => new(store, _messenger, _host);

        [Fact]
        public void Transcript_ShowsWhatIsSaved()
        {
            TranscriptSettingsViewModel vm = Transcript(new InMemorySettingsStore().With("TranscriptDockMode", "Floating").With("TranscriptExportFormat", "Json"));

            Assert.Equal("Floating", vm.TranscriptDockMode);
            Assert.Equal("Json", vm.TranscriptExportFormat);
        }

        [Theory]
        [InlineData("Left", TranscriptDockMode.Left)]
        [InlineData("Top", TranscriptDockMode.Top)]
        [InlineData("Right", TranscriptDockMode.Right)]
        [InlineData("Bottom", TranscriptDockMode.Bottom)]
        [InlineData("Floating", TranscriptDockMode.Floating)]
        [InlineData("Tabbed", TranscriptDockMode.Tabbed)]
        [InlineData("Hidden", TranscriptDockMode.Hidden)]
        public void Transcript_DockMode_SavesAndMovesTheLiveTranscript(string chosen, TranscriptDockMode expected)
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("TranscriptDockMode", chosen == "Left" ? "Right" : "Left");
            TranscriptSettingsViewModel vm = Transcript(store);

            vm.TranscriptDockMode = chosen;

            Assert.Equal(chosen, store["TranscriptDockMode"]);
            Assert.Equal([expected], _host.DockModes);
        }

        [Fact]
        public void Transcript_DockMode_IgnoresAnUnknownNameAndTheValueItAlreadyHas()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("TranscriptDockMode", "Left");
            TranscriptSettingsViewModel vm = Transcript(store);

            vm.TranscriptDockMode = "Sideways";
            vm.TranscriptDockMode = null!;
            vm.TranscriptDockMode = "Left";

            Assert.Equal("Left", store["TranscriptDockMode"]);
            Assert.Empty(_host.DockModes);
        }

        [Fact]
        public void Transcript_ExportFormat_Saves_WithNothingToApplyLive()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("TranscriptExportFormat", "TabDelimited");
            TranscriptSettingsViewModel vm = Transcript(store);

            vm.TranscriptExportFormat = "Json";
            vm.TranscriptExportFormat = null!;

            Assert.Equal("Json", store["TranscriptExportFormat"]);
            Assert.Empty(_host.DockModes);
        }

        #endregion

        #region The dialog

        private SettingsDialogViewModel Dialog(InMemorySettingsStore store, System.Action? syncBackup = null) =>
            new(store, _messenger, _host, _interaction, new FakeCredentialTester(), new FakePresetService(), syncBackup ?? (() => { }));

        [Fact]
        public void Dialog_SilentMode_CascadesIntoTheMetadataPanel()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("SilentMode", false).With("AutoSelectMovieTitle", false).With("AutoSelectTVShowTitle", false).With("ForceEnterSearchTerm", true);
            SettingsDialogViewModel dialog = Dialog(store);

            dialog.General.SilentMode = true;

            Assert.True(dialog.Metadata.AutoSelectMovieTitle);
            Assert.True(dialog.Metadata.AutoSelectTVShowTitle);
            Assert.False(dialog.Metadata.ForceEnterSearchTerm);
        }

        [Fact]
        public void Dialog_Reset_ReturnsToDefaults_ShowsThemOnEveryPanel_AndTellsTheMainWindow()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("StartMaximised", false).With("ForceUpdate", false);
            SettingsDialogViewModel dialog = Dialog(store);
            dialog.General.StartMaximised = true;
            dialog.Metadata.ForceUpdate = true;
            ChangeLog general = new(dialog.General);
            ChangeLog metadata = new(dialog.Metadata);

            dialog.General.ResetCommand.Execute(null);

            Assert.Equal(1, store.ResetCount);
            Assert.False(dialog.General.StartMaximised);
            Assert.False(dialog.Metadata.ForceUpdate);
            Assert.Contains(string.Empty, general.Names);
            Assert.Contains(string.Empty, metadata.Names);
            Assert.Equal(1, _host.StateInitialised);
            Assert.Equal(1, _host.DisplaySettingsApplied);
        }

        [Fact]
        public void Dialog_Reset_DeclinedChangesNothing()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("StartMaximised", false);
            SettingsDialogViewModel dialog = Dialog(store);
            dialog.General.StartMaximised = true;
            _interaction.ConfirmAnswer = false;

            dialog.General.ResetCommand.Execute(null);

            Assert.Equal(0, store.ResetCount);
            Assert.True(dialog.General.StartMaximised);
            Assert.Equal(0, _host.StateInitialised);
            Assert.Equal(0, _host.DisplaySettingsApplied);
        }

        [Fact]
        public void Dialog_Closing_SavesWhatIsStillBeingTyped_ThenBacksUp()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("AllowedFileTypes", "mkv").With("SearchTermFilters", "x");
            List<string> order = [];
            SettingsDialogViewModel dialog = Dialog(store, () => order.Add("backup:" + store["AllowedFileTypes"] + "/" + store["SearchTermFilters"]));
            dialog.General.AllowedFileTypes = "mkv;mp4";
            dialog.Metadata.SearchTermFilters = "y";

            dialog.Closing();

            Assert.Equal(["backup:mkv;mp4/y"], order);
        }

        [Fact]
        public void Dialog_ListsEveryPanel()
        {
            SettingsDialogViewModel dialog = Dialog(new InMemorySettingsStore());

            Assert.Contains(dialog.General, dialog.Panels);
            Assert.Contains(dialog.Metadata, dialog.Panels);
            Assert.Contains(dialog.Transcript, dialog.Panels);
        }

        #endregion
    }
}
