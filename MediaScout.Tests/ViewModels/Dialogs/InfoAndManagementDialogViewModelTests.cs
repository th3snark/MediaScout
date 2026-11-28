using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Helpers;
using MediaScout.MetadataService.Common;
using MediaScout.Messages;
using MediaScout.Models;
using MediaScout.ViewModels.Dialogs;
using Xunit;

namespace MediaScout.Tests
{
    // The folders, metadata-services, about, subtitle-management and update dialogs' logic, exercised without a window.
    public class InfoAndManagementDialogViewModelTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "MediaScoutDialogVm2_" + Guid.NewGuid().ToString("N"));

        public InfoAndManagementDialogViewModelTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }

        #region Folders

        [Fact]
        public void Folders_StartsWithTheGivenFolders()
        {
            FoldersViewModel movies = new(true, [@"D:\Movies", @"E:\Films"], _ => null, _ => true);
            FoldersViewModel tv = new(false, null, _ => null, _ => true);

            Assert.Equal([@"D:\Movies", @"E:\Films"], movies.Folders);
            Assert.Empty(tv.Folders);
        }

        [Fact]
        public void Folders_AddAppendsThePickedFolder_AndAskedForTheRightKind()
        {
            List<string> prompts = [];
            FoldersViewModel vm = new(true, [], prompt => { prompts.Add(prompt); return @"D:\New"; }, _ => true);
            FoldersViewModel tv = new(false, [], prompt => { prompts.Add(prompt); return null; }, _ => true);

            vm.AddCommand.Execute(null);
            tv.AddCommand.Execute(null);

            Assert.Equal([@"D:\New"], vm.Folders);
            Assert.Empty(tv.Folders);
            Assert.Equal(["Select Movie folder", "Select TV folder"], prompts);
        }

        [Fact]
        public void Folders_DeleteIsOnlyPossibleWithASelection_AndAsksFirst()
        {
            List<string> asked = [];
            bool answer = false;
            FoldersViewModel vm = new(true, [@"D:\Movies", @"E:\Films"], _ => null, folder => { asked.Add(folder); return answer; });
            Assert.False(vm.HasSelection);
            Assert.False(vm.DeleteCommand.CanExecute(null));

            vm.SelectedFolder = @"E:\Films";
            Assert.True(vm.HasSelection);
            Assert.True(vm.DeleteCommand.CanExecute(null));

            vm.DeleteCommand.Execute(null);
            Assert.Equal([@"D:\Movies", @"E:\Films"], vm.Folders);

            answer = true;
            vm.DeleteCommand.Execute(null);
            Assert.Equal([@"D:\Movies"], vm.Folders);
            Assert.Equal([@"E:\Films", @"E:\Films"], asked);
        }

        [Fact]
        public void Folders_OkAcceptsAndCancelDismisses()
        {
            FoldersViewModel vm = new(true, [], _ => null, _ => true);
            List<bool?> closed = [];
            vm.CloseRequested += closed.Add;

            vm.OkCommand.Execute(null);
            vm.CancelCommand.Execute(null);

            Assert.Equal([true, false], closed);
        }

        #endregion

        #region About

        [Fact]
        public void About_ShowsTheFullVersion()
        {
            Assert.Equal("Version: 3.0.59.7", AboutViewModel.FormatVersion(new Version(3, 0, 59, 7)));
            Assert.Equal("Version: 3.0.59.0", new AboutViewModel(false, new Version(3, 0, 59, 0)).VersionText);
        }

        [Fact]
        public void About_TheSplashHasNoOkButtonOrLinks_AndClosesWithoutAResult()
        {
            AboutViewModel splash = new(true, new Version(1, 0, 0, 0));
            AboutViewModel about = new(false, new Version(1, 0, 0, 0));
            List<bool?> splashClosed = [];
            List<bool?> aboutClosed = [];
            splash.CloseRequested += splashClosed.Add;
            about.CloseRequested += aboutClosed.Add;

            splash.OkCommand.Execute(null);
            about.OkCommand.Execute(null);

            Assert.False(splash.ShowButtonsAndLinks);
            Assert.True(about.ShowButtonsAndLinks);
            Assert.Equal([null], splashClosed);
            Assert.Equal([true], aboutClosed);
        }

        #endregion

        #region Metadata services

        [Fact]
        public async Task ServiceStatus_ShowsTheVersionLines_AndTheLatestSpecOnceChecked()
        {
            DateTimeOffset checkedAt = new(2026, 11, 14, 9, 30, 0, TimeSpan.Zero);
            MetadataServiceStatus status = new(new object(), "3", "3.0.0", _ => Task.FromResult(ApiSpecVersionInfo.Succeeded("3.1.2", checkedAt)));

            // The lines hold just the values (the dialog supplies the labels, so they line up in a column).
            Assert.Equal("3", status.ApiVersion);
            Assert.Equal("3.0.0", status.BuiltAgainst);
            Assert.Matches(@"^\d+\.\d+\.\d+$", status.LibraryVersion);
            Assert.Equal("-", status.LatestSpec);
            Assert.Equal(SpecStatus.Checking, status.Status);
            Assert.Equal("Checking...", status.StatusText);

            await status.CheckAsync(forceRefresh: false);

            Assert.StartsWith("3.1.2 (checked ", status.LatestSpec);
            Assert.Equal(SpecStatus.NewerAvailable, status.Status);
            Assert.Equal("Newer spec published", status.StatusText);
            Assert.False(status.IsChecking);
        }

        [Theory]
        [InlineData("3.0.0", "3.0.0", SpecStatus.UpToDate)]
        [InlineData("3.0", "3.0.0", SpecStatus.UpToDate)]
        [InlineData("2.9.1", "3.0.0", SpecStatus.UpToDate)]
        [InlineData("3.1.2", "3.0.0", SpecStatus.NewerAvailable)]
        [InlineData("4.0", "3.0.0", SpecStatus.NewerAvailable)]
        [InlineData("v3", "3.0.0", SpecStatus.Unknown)]
        [InlineData("3.0.0", "", SpecStatus.Unknown)]
        [InlineData(null, "3.0.0", SpecStatus.Unknown)]
        public void ServiceStatus_ComparesThePublishedSpecWithTheOneThisBuildWasMadeAgainst(string? latest, string built, SpecStatus expected) =>
            Assert.Equal(expected, MetadataServiceStatus.Compare(latest, built));

        [Fact]
        public async Task ServiceStatus_APublishedSpecThatMatchesIsUpToDate()
        {
            MetadataServiceStatus status = new(new object(), "4", "4.7.0", _ => Task.FromResult(ApiSpecVersionInfo.Succeeded("4.7.0", DateTimeOffset.UtcNow)));

            await status.CheckAsync(forceRefresh: false);

            Assert.Equal(SpecStatus.UpToDate, status.Status);
            Assert.Equal("Up to date", status.StatusText);
        }

        [Fact]
        public void ServiceStatus_HasATitle_AndARefreshNameThatSaysWhichServiceItRefreshes()
        {
            MetadataServiceStatus named = new(new object(), "3", "3.0.0", _ => Task.FromResult(ApiSpecVersionInfo.Failed("x", DateTimeOffset.UtcNow)), "The Movie Database (TMDb) API", "TMDb");
            MetadataServiceStatus unnamed = new(new object(), "3", "3.0.0", _ => Task.FromResult(ApiSpecVersionInfo.Failed("x", DateTimeOffset.UtcNow)));

            Assert.Equal("The Movie Database (TMDb) API", named.Title);
            Assert.Equal("Refresh TMDb", named.RefreshName);
            Assert.Equal("Refresh", unnamed.RefreshName);
        }

        [Fact]
        public async Task ServiceStatus_AFailedCheckSaysSo()
        {
            MetadataServiceStatus status = new(new object(), "4", "4.0.0", _ => Task.FromResult(ApiSpecVersionInfo.Failed("offline", DateTimeOffset.UtcNow)));

            await status.CheckAsync(forceRefresh: false);

            Assert.Equal("-", status.LatestSpec);
            Assert.Equal(SpecStatus.Unavailable, status.Status);
            Assert.Equal("Unable to check", status.StatusText);
        }

        [Fact]
        public async Task ServiceStatus_ACheckThatThrowsOrReturnsNothing_SaysUnableToCheck_AndNeverFails()
        {
            MetadataServiceStatus throwing = new(new object(), "3", "3.0.0", _ => throw new InvalidOperationException("boom"));
            MetadataServiceStatus nothing = new(new object(), "3", "3.0.0", _ => Task.FromResult<ApiSpecVersionInfo>(null!));

            await throwing.CheckAsync(forceRefresh: false);
            await nothing.CheckAsync(forceRefresh: false);

            Assert.Equal(SpecStatus.Unavailable, throwing.Status);
            Assert.Equal(SpecStatus.Unavailable, nothing.Status);
            Assert.Equal("Unable to check", throwing.StatusText);
            Assert.Equal("Unable to check", nothing.StatusText);
            Assert.False(throwing.IsChecking);
            Assert.True(throwing.RefreshCommand.CanExecute(null));
        }

        [Fact]
        public async Task ServiceStatus_RefreshIsDisabledWhileChecking_AndForcesAFreshCheck()
        {
            TaskCompletionSource<ApiSpecVersionInfo> gate = new();
            List<bool> forced = [];
            MetadataServiceStatus status = new(new object(), "3", "3.0.0", force => { forced.Add(force); return gate.Task; });

            Task running = status.CheckAsync(forceRefresh: false);
            Assert.False(status.RefreshCommand.CanExecute(null));
            Assert.True(status.IsChecking);

            gate.SetResult(ApiSpecVersionInfo.Succeeded("1.0", DateTimeOffset.UtcNow));
            await running;
            Assert.True(status.RefreshCommand.CanExecute(null));

            await status.RefreshCommand.ExecuteAsync(null);
            Assert.Equal([false, true], forced);
        }

        [Fact]
        public void ServiceStatus_TheLibraryVersionIsMajorMinorBuild()
        {
            string text = MetadataServiceStatus.FormatLibraryVersion(new object());

            Assert.Matches(@"^\d+\.\d+\.\d+$", text);
        }

        #endregion

        #region Subtitle management

        private sealed class Subtitles
        {
            public required SubtitleManagementViewModel Vm { get; init; }

            public required List<string> Confirmations { get; init; }

            public required List<string> Errors { get; init; }

            public required List<(string Text, MediaScoutMessage.MessageType Type)> Transcript { get; init; }

            public required List<string> Deleted { get; init; }
        }

        private Subtitles NewSubtitles(bool confirm = true, Func<string, bool>? failOn = null, params string[] files)
        {
            string video = Path.Combine(_dir, "Heat.mkv");
            File.WriteAllText(video, "v");
            foreach (string file in files)
            {
                File.WriteAllText(Path.Combine(_dir, file), new string('x', 2048));
            }

            WeakReferenceMessenger messenger = new();
            List<(string Text, MediaScoutMessage.MessageType Type)> transcript = [];
            messenger.Register<InfoAndManagementDialogViewModelTests, TranscriptLineMessage>(this, (r, m) => transcript.Add((m.Text, m.Type)));

            List<string> confirmations = [];
            List<string> errors = [];
            List<string> deleted = [];
            SubtitleManagementViewModel vm = new(
                new TranscriptContext(TranscriptMediaType.Movie, "Heat"), video, _dir, [".srt"], false, messenger,
                question => { confirmations.Add(question); return confirm; },
                errors.Add,
                path =>
                {
                    if (failOn?.Invoke(path) == true)
                    {
                        throw new IOException("in use");
                    }

                    deleted.Add(Path.GetFileName(path));
                    File.Delete(path);
                });
            return new Subtitles { Vm = vm, Confirmations = confirmations, Errors = errors, Transcript = transcript, Deleted = deleted };
        }

        [Fact]
        public void SubtitleManagement_ListsTheSidecarsInNameOrder_WithSizeAndNoSelection()
        {
            Subtitles s = NewSubtitles(files: ["Heat.fr.srt", "Heat.en.srt", "Other.en.srt", "Heat.mkv.txt"]);

            Assert.Equal("Heat", s.Vm.ItemName);
            Assert.Equal(["Heat.en.srt", "Heat.fr.srt"], s.Vm.Rows.Select(r => r.FileName));
            Assert.Equal("2 KB", s.Vm.Rows[0].SizeDisplay);
            Assert.False(s.Vm.IsEmpty);
            Assert.Null(s.Vm.SelectedRow);
            Assert.False(s.Vm.DeleteCommand.CanExecute(null));
            Assert.True(s.Vm.DeleteAllCommand.CanExecute(null));
        }

        [Fact]
        public void SubtitleManagement_ForAnEpisode_NamesTheEpisodeAsWellAsTheShow()
        {
            string video = Path.Combine(_dir, "Heat.S01E02.mkv");
            File.WriteAllText(video, "v");

            SubtitleManagementViewModel vm = new(
                new TranscriptContext(TranscriptMediaType.TVShow, "Heat", Season: 1, Episode: 2), video, _dir, [".srt"], false,
                new WeakReferenceMessenger(), _ => true, _ => { });

            Assert.Equal("Heat S01E02", vm.ItemName);
        }

        [Fact]
        public void SubtitleManagement_WithNoSidecars_IsEmpty_AndCannotDeleteAll()
        {
            Subtitles s = NewSubtitles();

            Assert.True(s.Vm.IsEmpty);
            Assert.False(s.Vm.DeleteAllCommand.CanExecute(null));
        }

        [Fact]
        public void SubtitleManagement_DeletesTheSelectedFile_AfterAsking_AndLogsIt()
        {
            Subtitles s = NewSubtitles(files: ["Heat.en.srt", "Heat.fr.srt"]);
            s.Vm.SelectedRow = s.Vm.Rows[0];
            Assert.True(s.Vm.DeleteCommand.CanExecute(null));

            s.Vm.DeleteCommand.Execute(null);

            Assert.Equal(["Delete \"Heat.en.srt\"?"], s.Confirmations);
            Assert.Equal(["Heat.en.srt"], s.Deleted);
            Assert.Equal(["Heat.fr.srt"], s.Vm.Rows.Select(r => r.FileName));
            Assert.Equal([("Deleting Subtitle Heat.en.srt", MediaScoutMessage.MessageType.Task), ("Done", MediaScoutMessage.MessageType.TaskResult)], s.Transcript);
            Assert.Null(s.Vm.SelectedRow);
        }

        [Fact]
        public void SubtitleManagement_DecliningTheQuestion_DeletesNothing()
        {
            Subtitles s = NewSubtitles(confirm: false, files: ["Heat.en.srt"]);
            s.Vm.SelectedRow = s.Vm.Rows[0];

            s.Vm.DeleteCommand.Execute(null);

            Assert.Empty(s.Deleted);
            Assert.Single(s.Vm.Rows);
            Assert.Empty(s.Transcript);
        }

        [Fact]
        public void SubtitleManagement_DeleteAllRemovesEverything_AndSaysHowMany()
        {
            Subtitles s = NewSubtitles(files: ["Heat.en.srt", "Heat.fr.srt"]);

            s.Vm.DeleteAllCommand.Execute(null);

            Assert.Equal(["Delete all 2 subtitle file(s) listed above?"], s.Confirmations);
            Assert.Equal(2, s.Deleted.Count);
            Assert.True(s.Vm.IsEmpty);
            Assert.Contains(("Deleting 2 Subtitle(s)", MediaScoutMessage.MessageType.Task), s.Transcript);
            Assert.Contains(("Done", MediaScoutMessage.MessageType.TaskResult), s.Transcript);
        }

        [Fact]
        public void SubtitleManagement_AFileThatCannotBeDeleted_IsReported_AndCountedOut()
        {
            Subtitles s = NewSubtitles(failOn: path => path.EndsWith("Heat.fr.srt", StringComparison.Ordinal), files: ["Heat.en.srt", "Heat.fr.srt"]);

            s.Vm.DeleteAllCommand.Execute(null);

            Assert.Equal(["Unable to delete \"Heat.fr.srt\": in use"], s.Errors);
            Assert.Equal(["Heat.fr.srt"], s.Vm.Rows.Select(r => r.FileName));
            Assert.Contains(("Deleted 1 of 2", MediaScoutMessage.MessageType.TaskResult), s.Transcript);
        }

        [Fact]
        public void SubtitleManagement_ADeletedFileIsAnnouncedToTheRestOfTheApp()
        {
            WeakReferenceMessenger messenger = new();
            List<string> changed = [];
            messenger.Register<InfoAndManagementDialogViewModelTests, SubtitleFileChangedMessage>(this, (r, m) => changed.Add(Path.GetFileName(m.FilePath)));
            string video = Path.Combine(_dir, "Heat.mkv");
            File.WriteAllText(video, "v");
            File.WriteAllText(Path.Combine(_dir, "Heat.en.srt"), "x");
            SubtitleManagementViewModel vm = new(new TranscriptContext(TranscriptMediaType.Movie, "Heat"), video, _dir, [".srt"], false, messenger, _ => true, _ => { }, File.Delete);

            vm.SelectedRow = vm.Rows[0];
            vm.DeleteCommand.Execute(null);

            Assert.Equal(["Heat.en.srt"], changed);
        }

        #endregion

        #region Update

        private sealed class FakeUpdateClient : IUpdateClient
        {
            public bool IsInstalled { get; set; } = true;

            public string CurrentVersion { get; set; } = "3.0.59";

            public UpdateOffer? Offer { get; set; }

            public Exception? CheckFails { get; set; }

            public Exception? DownloadFails { get; set; }

            public List<string> Calls { get; } = [];

            public Task<UpdateOffer?> CheckForUpdatesAsync()
            {
                Calls.Add("check");
                return CheckFails != null ? Task.FromException<UpdateOffer?>(CheckFails) : Task.FromResult(Offer);
            }

            public Task DownloadAsync(UpdateOffer offer, Action<int> progress)
            {
                Calls.Add("download");
                if (DownloadFails != null)
                {
                    return Task.FromException(DownloadFails);
                }

                progress(40);
                progress(100);
                return Task.CompletedTask;
            }

            public void ApplyAndRestart(UpdateOffer offer) => Calls.Add("restart");
        }

        private static UpdateViewModel NewUpdate(FakeUpdateClient client, UpdateOffer? preloaded = null, bool confirm = true, List<string>? questions = null) =>
            new(client, preloaded, q => { questions?.Add(q); return confirm; }, () => client.Calls.Add("flush"));

        [Fact]
        public async Task Update_OutsideAnInstalledCopy_SaysItCannotCheck()
        {
            FakeUpdateClient client = new() { IsInstalled = false };
            UpdateViewModel vm = NewUpdate(client);

            await vm.LoadAsync();

            Assert.StartsWith("Checking for updates isn't available", vm.Status);
            Assert.False(vm.IsUpdateAvailable);
            Assert.DoesNotContain("check", client.Calls);
        }

        [Fact]
        public async Task Update_WhenCurrent_SaysSo()
        {
            UpdateViewModel vm = NewUpdate(new FakeUpdateClient());

            await vm.LoadAsync();

            Assert.Equal("You're running the latest version (v3.0.59).", vm.Status);
            Assert.False(vm.IsUpdateAvailable);
        }

        [Fact]
        public async Task Update_WhenOneIsAvailable_OffersIt()
        {
            UpdateViewModel vm = NewUpdate(new FakeUpdateClient { Offer = new UpdateOffer("3.0.60", new object()) });

            await vm.LoadAsync();

            Assert.Equal("Version 3.0.60 is available (you have v3.0.59).", vm.Status);
            Assert.True(vm.IsUpdateAvailable);
            Assert.True(vm.InstallCommand.CanExecute(null));
        }

        [Fact]
        public async Task Update_AFailedCheck_ReportsWhy()
        {
            UpdateViewModel vm = NewUpdate(new FakeUpdateClient { CheckFails = new InvalidOperationException("offline") });

            await vm.LoadAsync();

            Assert.Equal("Could not check for updates: offline", vm.Status);
        }

        [Fact]
        public async Task Update_AnUpdateFoundAtStartup_IsShownWithoutCheckingAgain()
        {
            FakeUpdateClient client = new();
            UpdateViewModel vm = NewUpdate(client, preloaded: new UpdateOffer("3.0.61", new object()));

            await vm.LoadAsync();

            Assert.Equal("Version 3.0.61 is available (you have v3.0.59).", vm.Status);
            Assert.DoesNotContain("check", client.Calls);
        }

        [Fact]
        public async Task Update_Installing_DownloadsThenFlushesSettingsThenRestarts()
        {
            FakeUpdateClient client = new();
            List<string> questions = [];
            UpdateViewModel vm = NewUpdate(client, new UpdateOffer("3.0.60", new object()), questions: questions);
            await vm.LoadAsync();

            await vm.InstallCommand.ExecuteAsync(null);

            Assert.Equal(["Download and install version 3.0.60 now? MediaScout will restart to apply it."], questions);
            Assert.Equal(["download", "flush", "restart"], client.Calls);
            Assert.Equal(100, vm.Progress);
            Assert.Equal("Restarting to install the update...", vm.Status);
        }

        [Fact]
        public async Task Update_DecliningTheQuestion_DownloadsNothing()
        {
            FakeUpdateClient client = new();
            UpdateViewModel vm = NewUpdate(client, new UpdateOffer("3.0.60", new object()), confirm: false);
            await vm.LoadAsync();

            await vm.InstallCommand.ExecuteAsync(null);

            Assert.Empty(client.Calls);
            Assert.False(vm.ShowProgress);
        }

        [Fact]
        public async Task Update_AFailedDownload_ReportsIt_AndCanBeRetried()
        {
            FakeUpdateClient client = new() { DownloadFails = new InvalidOperationException("disk full") };
            UpdateViewModel vm = NewUpdate(client, new UpdateOffer("3.0.60", new object()));
            await vm.LoadAsync();

            await vm.InstallCommand.ExecuteAsync(null);

            Assert.Equal("Update failed: disk full", vm.Status);
            Assert.False(vm.ShowProgress);
            Assert.False(vm.IsBusy);
            Assert.True(vm.InstallCommand.CanExecute(null));
            Assert.True(vm.CloseCommand.CanExecute(null));
            Assert.DoesNotContain("restart", client.Calls);
        }

        #endregion
    }
}
