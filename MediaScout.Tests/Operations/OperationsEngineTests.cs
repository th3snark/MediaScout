using System;
using System.Collections.Generic;
using System.Windows.Shell;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Helpers;
using MediaScout.Messages;
using MediaScout.Services;
using MediaScout.ViewModels;
using Xunit;

namespace MediaScout.Tests
{
    // The engine owns the busy gate, the thread list and what the cancel bar / taskbar show. It talks only to the bar view
    // model and the messenger, so it can be driven here with no window behind it.
    public class OperationsEngineTests
    {
        private readonly OperationBarViewModel _bar = new();
        private readonly WeakReferenceMessenger _messenger = new();
        private readonly List<(string Text, MediaScoutMessage.MessageType Type)> _transcript = [];
        private readonly OperationsEngine _engine;

        public OperationsEngineTests()
        {
            _messenger.Register<OperationsEngineTests, TranscriptLineMessage>(this, (r, m) => r._transcript.Add((m.Text, m.Type)));
            _engine = new OperationsEngine((JumpList?)null, _bar, _messenger);
        }

        private AsyncOperation Start(string name)
        {
            _engine.ShowCancelButtons();
            AsyncOperation thread = new(name);
            _engine.Threads.Add(thread);
            return thread;
        }

        [Fact]
        public void TheGate_AdmitsOneOperationAtATime_AndReportsBusyChanges()
        {
            List<bool> changes = [];
            _engine.BusyChanged += changes.Add;

            Assert.True(_engine.TryBeginOperation());
            Assert.False(_engine.TryBeginOperation());
            Assert.True(_engine.IsBusy);

            _engine.EndOperation();

            Assert.False(_engine.IsBusy);
            Assert.True(_engine.TryBeginOperation());
            Assert.Equal([true, false, true], changes);
        }

        [Fact]
        public void ShowingAndHidingTheCancelButtons_DrivesTheBar_AndHidingAlsoClearsPause()
        {
            _engine.ShowCancelButtons();
            Assert.True(_bar.IsVisible);

            _engine.TogglePause();
            Assert.True(_bar.IsPaused);

            _engine.HideCancelButtons();
            Assert.False(_bar.IsVisible);
            Assert.False(_bar.IsPaused);
        }

        [Fact]
        public void CompletingTheLastOperation_PutsTheBarAway_AndWritesTheOutcome()
        {
            AsyncOperation thread = Start("Fetching \"Heat\"");
            _engine.MaxValue = 5;
            _engine.CurrentValue = 3;
            _bar.ProgressState = TaskbarItemProgressState.Normal;

            _engine.CompleteOperation(thread, "Done", true);

            Assert.True(thread.IsCancellationRequested, "completing releases anything still waiting on the operation");
            Assert.Empty(_engine.Threads);
            Assert.False(_bar.IsVisible);
            Assert.Equal(TaskbarItemProgressState.None, _bar.ProgressState);
            Assert.Equal(0, _engine.MaxValue);
            Assert.Equal(0, _engine.CurrentValue);
            Assert.Equal([("Fetching \"Heat\": Done", MediaScoutMessage.MessageType.Task)], _transcript);
        }

        [Fact]
        public void CompletingOneOfTwoOperations_LeavesTheBarUp()
        {
            AsyncOperation outer = Start("Processing Movies");
            AsyncOperation inner = Start("Processing Selected Movie Files");

            _engine.CompleteOperation(inner, "Done", true);

            Assert.True(_bar.IsVisible);
            Assert.Equal([outer], _engine.Threads);
        }

        [Fact]
        public void CompletingWithoutAReset_LeavesTheBarUp()
        {
            AsyncOperation thread = Start("Reloading");

            _engine.CompleteOperation(thread, "Done", false);

            Assert.True(_bar.IsVisible);
        }

        [Theory]
        [InlineData("Done", MediaScoutMessage.MessageType.Task)]
        [InlineData("Canceled", MediaScoutMessage.MessageType.Warning)]
        [InlineData("Error", MediaScoutMessage.MessageType.Error)]
        public void TheOutcomeIsWrittenInTheMatchingStyle(string reason, MediaScoutMessage.MessageType expected)
        {
            AsyncOperation thread = Start("Processing");

            _engine.CompleteOperation(thread, reason, true);

            Assert.Equal(expected, Assert.Single(_transcript).Type);
        }

        [Fact]
        public void TheCompletedEvent_IsRaisedAfterTheThreadLeavesTheList()
        {
            AsyncOperation thread = Start("Loading Movies");
            List<(string? Name, int Threads)> seen = [];
            _engine.OperationCompleted += (t, reason, reset) => seen.Add((t?.Name, _engine.Threads.Count));

            _engine.CompleteOperation(thread, "3 movies", true);

            Assert.Equal([("Loading Movies", 0)], seen);
        }

        [Fact]
        public void CancelOperation_AnnouncesItAsAnInterruption_AndCancelsTheLatestOperation()
        {
            Start("Fetching All Movies");
            AsyncOperation latest = Start("Fetching \"Heat\"");

            _engine.CancelOperation(null);

            Assert.True(latest.IsCancellationRequested);
            Assert.Equal([("Operation Aborted: Fetching \"Heat\"", MediaScoutMessage.MessageType.Interruption)], _transcript);
        }

        [Fact]
        public void AbortAllThreads_CancelsEveryOperation_AndClearsTheList()
        {
            AsyncOperation a = Start("A");
            AsyncOperation b = Start("B");

            _engine.AbortAllThreads();

            Assert.True(a.IsCancellationRequested);
            Assert.True(b.IsCancellationRequested);
            Assert.Empty(_engine.Threads);
            Assert.False(_bar.IsVisible);
            Assert.Equal([("All Operations Aborted", MediaScoutMessage.MessageType.Interruption)], _transcript);
        }

        [Fact]
        public void AbortAllThreads_WithNothingRunning_SaysNothing()
        {
            _engine.AbortAllThreads();

            Assert.Empty(_transcript);
        }

        [Fact]
        public void CancelCurrentItem_InABatch_OnlySkipsTheItem()
        {
            AsyncOperation thread = Start("Fetching All Movies");
            thread.BeginItem();

            _engine.CancelCurrentItem(null);

            Assert.True(thread.IsCurrentItemCancellationRequested);
            Assert.False(thread.IsCancellationRequested);
            Assert.Equal([thread], _engine.Threads);
            Assert.Empty(_transcript);
        }

        [Fact]
        public void CancelCurrentItem_ForASingleOperation_CancelsTheWholeOperation()
        {
            AsyncOperation thread = Start("Fetching \"Heat\"");

            _engine.CancelCurrentItem(null);

            Assert.True(thread.IsCancellationRequested);
            Assert.Empty(_engine.Threads);
        }

        [Fact]
        public void TogglePause_HoldsAndReleasesEveryOperation_AndSaysSo()
        {
            AsyncOperation thread = Start("Processing");

            _engine.TogglePause();
            Assert.True(_bar.IsPaused);
            Assert.False(thread.PauseGate.IsSet);
            Assert.Equal(TaskbarItemProgressState.Paused, _bar.ProgressState);

            _engine.TogglePause();
            Assert.False(_bar.IsPaused);
            Assert.True(thread.PauseGate.IsSet);
            Assert.Equal(TaskbarItemProgressState.Normal, _bar.ProgressState);

            Assert.Equal(["All Operations Paused", "All Operations Resumed"], _transcript.ConvertAll(l => l.Text));
        }

        [Fact]
        public void ReportOperationException_ACancelReadsAsCanceled_AnythingElseAsAnError()
        {
            AsyncOperation first = Start("First");
            _engine.ReportOperationException(first, new OperationCanceledException());
            AsyncOperation second = Start("Second");
            _engine.ReportOperationException(second, new InvalidOperationException("boom"));

            Assert.Equal(
                [("First: Canceled", MediaScoutMessage.MessageType.Warning), ("boom", MediaScoutMessage.MessageType.Error), ("Second: Error", MediaScoutMessage.MessageType.Error)],
                _transcript);
        }

        [Fact]
        public void TaskbarProgress_FillsAsItemsFinish_AndClearsOnTheLastOne()
        {
            _engine.MaxValue = 4;

            _engine.SetTaskbarProgressValue(1);
            Assert.Equal(TaskbarItemProgressState.Normal, _bar.ProgressState);
            Assert.Equal(0.25, _bar.ProgressValue);

            _engine.SetTaskbarProgressValue(4);
            Assert.Equal(TaskbarItemProgressState.None, _bar.ProgressState);
        }
    }
}
