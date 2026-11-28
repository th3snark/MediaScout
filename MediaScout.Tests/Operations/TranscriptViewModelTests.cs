using System.Linq;
using MediaScout.Models;
using MediaScout.Services;
using MediaScout.Tests.Support;
using MediaScout.ViewModels;
using Xunit;

namespace MediaScout.Tests
{
    // How operation messages become transcript rows: a result or error replies to the Task line above it instead of adding a row.
    public class TranscriptViewModelTests
    {
        private static TranscriptViewModel Create(bool confirmClear = true) =>
            new(FakeService.Create<IDialogService>(("ShowConfirmation", confirmClear)));

        [Fact]
        public void ATaskResult_RepliesOnTheTaskRow()
        {
            TranscriptViewModel transcript = Create();

            transcript.AddMessage("Saving Metadata as tvshow.nfo", MediaScoutMessage.MessageType.Task);
            transcript.AddMessage("Done", MediaScoutMessage.MessageType.TaskResult);

            Assert.Equal("Saving Metadata as tvshow.nfo: Done", Assert.Single(transcript.Entries).Text);
        }

        [Fact]
        public void GoToBottomAndTop_SelectTheLastAndFirstRow_AndRaiseNavigation()
        {
            TranscriptViewModel transcript = Create();
            transcript.AddMessage("one", MediaScoutMessage.MessageType.Task);
            transcript.AddMessage("two", MediaScoutMessage.MessageType.Task);
            transcript.AddMessage("three", MediaScoutMessage.MessageType.Task);
            TranscriptEntry? navigatedTo = null;
            transcript.NavigatedToEntry += (_, entry) => navigatedTo = entry;

            transcript.GoToBottomCommand.Execute(null);
            Assert.Equal("three", transcript.SelectedEntry?.Text);
            Assert.Same(transcript.SelectedEntry, navigatedTo);

            transcript.GoToTopCommand.Execute(null);
            Assert.Equal("one", transcript.SelectedEntry?.Text);
            Assert.Same(transcript.SelectedEntry, navigatedTo);
        }

        [Fact]
        public void GoToBottomAndTop_DoNothingOnAnEmptyTranscript()
        {
            TranscriptViewModel transcript = Create();

            transcript.GoToBottomCommand.Execute(null);
            transcript.GoToTopCommand.Execute(null);

            Assert.Null(transcript.SelectedEntry);
        }

        [Fact]
        public void AnOrphanedTaskResult_IsDropped()
        {
            TranscriptViewModel transcript = Create();

            transcript.AddMessage("Done", MediaScoutMessage.MessageType.TaskResult);

            Assert.Empty(transcript.Entries);
        }

        [Fact]
        public void AResultIsOnlyAcceptedOnce_ForTheTaskItReplies()
        {
            TranscriptViewModel transcript = Create();
            transcript.AddMessage("Task", MediaScoutMessage.MessageType.Task);
            transcript.AddMessage("one", MediaScoutMessage.MessageType.TaskResult);

            transcript.AddMessage("two", MediaScoutMessage.MessageType.TaskResult);

            Assert.Equal("Task: one", Assert.Single(transcript.Entries).Text);
        }

        [Fact]
        public void AnUnrelatedMessageInBetween_StopsTheTaskWaitingForItsResult()
        {
            TranscriptViewModel transcript = Create();
            transcript.AddMessage("Task", MediaScoutMessage.MessageType.Task);
            transcript.AddMessage("All Operations Paused", MediaScoutMessage.MessageType.Interruption);

            transcript.AddMessage("Done", MediaScoutMessage.MessageType.TaskResult);

            Assert.Equal(["Task", "All Operations Paused"], transcript.Entries.Select(e => e.Text));
        }

        [Fact]
        public void ATaskError_RepliesAndPromotesTheRowToAnError()
        {
            TranscriptViewModel transcript = Create();
            transcript.AddMessage("Saving", MediaScoutMessage.MessageType.Task);

            transcript.AddMessage("disk full", MediaScoutMessage.MessageType.TaskError);

            TranscriptEntry entry = Assert.Single(transcript.Entries);
            Assert.Equal("Saving: disk full", entry.Text);
            Assert.Equal(MediaScoutMessage.MessageType.TaskError, entry.MessageType);
            Assert.Equal(1, transcript.ErrorCount);
        }

        [Fact]
        public void AnOrphanedTaskError_StillGetsItsOwnRow()
        {
            TranscriptViewModel transcript = Create();

            transcript.AddMessage("disk full", MediaScoutMessage.MessageType.TaskError);

            Assert.Equal("disk full", Assert.Single(transcript.Entries).Text);
            Assert.Equal(1, transcript.ErrorCount);
        }

        [Fact]
        public void ATaskWarning_RepliesAndPromotesTheRowToAWarning()
        {
            TranscriptViewModel transcript = Create();
            transcript.AddMessage("Reading Technical Info", MediaScoutMessage.MessageType.Task);

            transcript.AddMessage("no ffprobe", MediaScoutMessage.MessageType.TaskWarning);

            Assert.Equal("Reading Technical Info: no ffprobe", Assert.Single(transcript.Entries).Text);
            Assert.Equal(1, transcript.WarningCount);
            Assert.Equal(0, transcript.MessageCount);
        }

        [Theory]
        [InlineData(MediaScoutMessage.MessageType.Error)]
        [InlineData(MediaScoutMessage.MessageType.FatalError)]
        [InlineData(MediaScoutMessage.MessageType.Interruption)]
        [InlineData(MediaScoutMessage.MessageType.Warning)]
        public void AnIndependentMessage_AddsARow_AndEndsTheWait(MediaScoutMessage.MessageType type)
        {
            TranscriptViewModel transcript = Create();
            transcript.AddMessage("Task", MediaScoutMessage.MessageType.Task);
            transcript.AddMessage("independent", type);

            transcript.AddMessage("late result", MediaScoutMessage.MessageType.TaskResult);

            Assert.Equal(["Task", "independent"], transcript.Entries.Select(e => e.Text));
        }

        [Fact]
        public void ClearingTheTranscript_ForgetsTheTaskWaitingForAResult()
        {
            TranscriptViewModel transcript = Create();
            transcript.AddMessage("Task", MediaScoutMessage.MessageType.Task);

            transcript.ClearTranscriptCommand.Execute(null);
            transcript.AddMessage("late result", MediaScoutMessage.MessageType.TaskResult);

            Assert.Empty(transcript.Entries);
        }
    }
}
