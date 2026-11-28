using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Shell;
using MediaScout.Helpers;
using MediaScout.Services;
using Xunit;

namespace MediaScout.Tests
{
    // The shared run-an-operation pattern behind Fetch (and, as they move over, Strip and Process): busy gate, cancel bar,
    // per-item loop, and how each way an item can end is announced.
    public class OperationRunnerTests
    {
        private sealed class RecordingEngine : IOperationsEngine
        {
            public List<string> Events { get; } = [];

            public bool Busy { get; set; }

            public Collection<AsyncOperation> Threads { get; } = [];

            public int MaxValue { get; set; }

            public int CurrentValue { get; set; }

            public bool IsBusy => Busy;

            public event Action<bool>? BusyChanged { add { } remove { } }

            public bool TryBeginOperation()
            {
                if (Busy)
                {
                    return false;
                }

                Busy = true;
                Events.Add("begin");
                return true;
            }

            public void EndOperation()
            {
                Busy = false;
                Events.Add("end");
            }

            public void ShowCancelButtons() => Events.Add("show");

            public void CompleteOperation(AsyncOperation thread, string reason, bool reset) => Events.Add("complete:" + reason);

            public void ReportOperationException(AsyncOperation thread, Exception ex) => Events.Add("report:" + ex.Message);

            public event Action<AsyncOperation?, string?, bool>? OperationCompleted { add { } remove { } }

            public void AbortAllThreads() => throw new NotSupportedException();

            public void CancelOperation(AsyncOperation? thread) => throw new NotSupportedException();

            public void CancelCurrentItem(AsyncOperation? thread) => throw new NotSupportedException();

            public void SetCancelButtons() => throw new NotSupportedException();

            public void HideCancelButtons() => throw new NotSupportedException();

            public void TogglePause() => throw new NotSupportedException();

            public void SetTaskbarProgressStatus(TaskbarItemProgressState state) => throw new NotSupportedException();

            public void SetTaskbarProgressValue(int value) => Events.Add("progress:" + value);
        }

        private static (List<string> Log, Action<string, MediaScoutMessage.MessageType> Write) Transcript()
        {
            List<string> log = [];
            return (log, (text, _) => log.Add(text));
        }

        [Fact]
        public async Task Single_TakesTheGate_ShowsTheCancelBar_AndCompletesDone()
        {
            RecordingEngine engine = new();

            await engine.RunSingleAsync("Fetching \"Heat\"", _ => Task.FromResult(DecisionType.Continue), beforeStart: () => engine.Events.Add("before"));

            Assert.Equal(["begin", "before", "show", "complete:Done", "end"], engine.Events);
            Assert.False(engine.Busy);
        }

        [Fact]
        public async Task Single_ACancelDecision_CompletesAsCanceled()
        {
            RecordingEngine engine = new();

            await engine.RunSingleAsync("Fetching", _ => Task.FromResult(DecisionType.Cancel));

            Assert.Equal(["begin", "show", "complete:Canceled", "end"], engine.Events);
        }

        [Fact]
        public async Task Single_WhenAnotherOperationIsRunning_DoesNothing()
        {
            RecordingEngine engine = new() { Busy = true };
            bool ran = false;

            await engine.RunSingleAsync("Fetching", _ => { ran = true; return Task.FromResult(DecisionType.Continue); });

            Assert.False(ran);
            Assert.Empty(engine.Events);
            Assert.True(engine.Busy, "the other operation's gate must be left alone");
        }

        [Fact]
        public async Task Single_AUserCancel_IsNotReportedAgain_AndStillReleasesTheGate()
        {
            RecordingEngine engine = new();

            await engine.RunSingleAsync("Fetching", thread =>
            {
                thread.Cts.Cancel();
                throw new OperationCanceledException(thread.Cts.Token);
            });

            Assert.Equal(["begin", "show", "end"], engine.Events);
        }

        [Fact]
        public async Task Single_AFailure_IsReported_AndStillReleasesTheGate()
        {
            RecordingEngine engine = new();

            await engine.RunSingleAsync("Fetching", _ => throw new InvalidOperationException("boom"));

            Assert.Equal(["begin", "show", "report:boom", "end"], engine.Events);
        }

        [Fact]
        public async Task Batch_RunsEveryItemInOrder_LogsTheHeader_AndCompletesDone()
        {
            RecordingEngine engine = new();
            (List<string> log, var write) = Transcript();
            List<string> seen = [];

            await engine.RunBatchAsync("Fetching All Movies", new[] { "A", "B", "C" }, item => item, (item, _) =>
            {
                seen.Add(item);
                return Task.FromResult(DecisionType.Continue);
            }, write, onItemStart: item => seen.Add("start " + item), beforeStart: () => engine.Events.Add("before"));

            Assert.Equal(["start A", "A", "start B", "B", "start C", "C"], seen);
            Assert.Equal(["Fetching All Movies - 3 item(s)"], log);
            Assert.Equal(["begin", "before", "show", "complete:Done", "end"], engine.Events);
        }

        [Fact]
        public async Task Batch_ASkippedItem_IsLogged_AndTheBatchCarriesOn()
        {
            RecordingEngine engine = new();
            (List<string> log, var write) = Transcript();
            List<string> seen = [];

            await engine.RunBatchAsync("Fetching", new[] { "A", "B" }, item => item, (item, _) =>
            {
                seen.Add(item);
                return Task.FromResult(item == "A" ? DecisionType.Skip : DecisionType.Continue);
            }, write);

            Assert.Equal(["A", "B"], seen);
            Assert.Contains("Skipped \"A\"", log);
            Assert.Contains("complete:Done", engine.Events);
        }

        [Fact]
        public async Task Batch_ACancelDecision_StopsTheBatch_AsCanceled()
        {
            RecordingEngine engine = new();
            (_, var write) = Transcript();
            List<string> seen = [];

            await engine.RunBatchAsync("Fetching", new[] { "A", "B", "C" }, item => item, (item, _) =>
            {
                seen.Add(item);
                return Task.FromResult(item == "B" ? DecisionType.Cancel : DecisionType.Continue);
            }, write);

            Assert.Equal(["A", "B"], seen);
            Assert.Equal(["begin", "show", "complete:Canceled", "end"], engine.Events);
        }

        [Fact]
        public async Task Batch_SkippingTheCurrentItem_AbandonsOnlyThatItem()
        {
            RecordingEngine engine = new();
            (List<string> log, var write) = Transcript();
            List<string> seen = [];

            await engine.RunBatchAsync("Fetching", new[] { "A", "B" }, item => item, (item, thread) =>
            {
                seen.Add(item);
                if (item == "A")
                {
                    thread.CancelCurrentItem();
                    throw new OperationCanceledException(thread.CurrentItemToken);
                }

                return Task.FromResult(DecisionType.Continue);
            }, write);

            Assert.Equal(["A", "B"], seen);
            Assert.Contains("Skipped (Canceled): \"A\"", log);
            Assert.Contains("complete:Done", engine.Events);
        }

        [Fact]
        public async Task Batch_ACancelBetweenItems_StopsWithoutAnotherAnnouncement()
        {
            RecordingEngine engine = new();
            (_, var write) = Transcript();
            List<string> seen = [];

            await engine.RunBatchAsync("Fetching", new[] { "A", "B" }, item => item, (item, thread) =>
            {
                seen.Add(item);
                thread.Cts.Cancel(); // Cancel All was pressed; the engine has already announced it
                return Task.FromResult(DecisionType.Continue);
            }, write);

            Assert.Equal(["A"], seen);
            Assert.Equal(["begin", "show", "end"], engine.Events);
        }

        [Fact]
        public async Task Batch_AFailure_IsReported_AndStillReleasesTheGate()
        {
            RecordingEngine engine = new();
            (_, var write) = Transcript();

            await engine.RunBatchAsync("Fetching", new[] { "A" }, item => item, (_, _) => throw new InvalidOperationException("boom"), write);

            Assert.Equal(["begin", "show", "report:boom", "end"], engine.Events);
            Assert.DoesNotContain("complete:Done", engine.Events);
        }

        [Fact]
        public async Task Batch_WithProgress_CountsEveryFinishedItem()
        {
            RecordingEngine engine = new();
            (_, var write) = Transcript();

            await engine.RunBatchAsync("Stripping", new[] { "A", "B", "C" }, item => item, (_, _) => Task.CompletedTask, write, reportProgress: true);

            Assert.Equal(3, engine.MaxValue);
            Assert.Equal(["begin", "show", "progress:1", "progress:2", "progress:3", "complete:Done", "end"], engine.Events);
        }

        [Fact]
        public async Task Batch_WithoutProgress_LeavesTheProgressBarAlone()
        {
            RecordingEngine engine = new();
            (_, var write) = Transcript();

            await engine.RunBatchAsync("Fetching", new[] { "A", "B" }, item => item, (_, _) => Task.CompletedTask, write);

            Assert.Equal(0, engine.MaxValue);
            Assert.DoesNotContain(engine.Events, e => e.StartsWith("progress:", StringComparison.Ordinal));
        }

        [Fact]
        public async Task Batch_ASkippedItem_StillCountsTowardsProgress()
        {
            RecordingEngine engine = new();
            (_, var write) = Transcript();

            await engine.RunBatchAsync("Stripping", new[] { "A", "B" }, item => item, (item, thread) =>
            {
                if (item == "A")
                {
                    thread.CancelCurrentItem();
                    throw new OperationCanceledException(thread.CurrentItemToken);
                }

                return Task.CompletedTask;
            }, write, reportProgress: true);

            Assert.Equal(["begin", "show", "progress:1", "progress:2", "complete:Done", "end"], engine.Events);
        }

        [Fact]
        public async Task Batch_ChangingTheListWhileItRuns_DoesNotBreakTheLoop()
        {
            RecordingEngine engine = new();
            (_, var write) = Transcript();
            ObservableCollection<string> items = ["A", "B", "C"];
            List<string> seen = [];

            await engine.RunBatchAsync("Stripping", items, item => item, (item, _) =>
            {
                seen.Add(item);
                items[1] = "changed"; // what a Changed message handler may do to the list being walked
                return Task.CompletedTask;
            }, write);

            Assert.Equal(["A", "B", "C"], seen);
            Assert.Contains("complete:Done", engine.Events);
        }

        [Fact]
        public async Task Single_WithNoOutcomeOfItsOwn_CompletesDone_AndALateUserCancelStaysSilent()
        {
            RecordingEngine done = new();
            await done.RunSingleAsync("Stripping", _ => Task.CompletedTask);
            Assert.Equal(["begin", "show", "complete:Done", "end"], done.Events);

            RecordingEngine cancelled = new();
            await cancelled.RunSingleAsync("Stripping", thread =>
            {
                thread.Cts.Cancel();
                thread.Cts.Token.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            });
            Assert.Equal(["begin", "show", "end"], cancelled.Events);
        }

        [Fact]
        public async Task Exclusive_HoldsTheGateForTheBody_AndReleasesItWhenTheBodyFails()
        {
            RecordingEngine engine = new();

            await Assert.ThrowsAsync<InvalidOperationException>(() => engine.RunExclusiveAsync(() =>
            {
                Assert.True(engine.Busy);
                throw new InvalidOperationException("boom");
            }));

            Assert.False(engine.Busy);
            Assert.Equal(["begin", "end"], engine.Events);
        }

        [Fact]
        public async Task Exclusive_WhenBusy_DoesNotRunTheBody()
        {
            RecordingEngine engine = new() { Busy = true };
            bool ran = false;

            await engine.RunExclusiveAsync(() => { ran = true; return Task.CompletedTask; });

            Assert.False(ran);
            Assert.Empty(engine.Events);
        }

        [Fact]
        public async Task Batch_PrepareThatSkips_EndsTheRunWithoutTouchingAnyItem()
        {
            RecordingEngine engine = new();
            (_, var write) = Transcript();
            bool touched = false;

            await engine.RunBatchAsync("Processing", new[] { "A", "B" }, item => item, (_, _) => { touched = true; return Task.FromResult(DecisionType.Continue); },
                write, prepare: _ => Task.FromResult(DecisionType.Skip), afterItems: () => touched = true);

            Assert.False(touched);
            Assert.Equal(["begin", "show", "complete:Done", "end"], engine.Events);
        }

        [Fact]
        public async Task Batch_PrepareThatCancels_EndsTheRunAsCanceled()
        {
            RecordingEngine engine = new();
            (_, var write) = Transcript();

            await engine.RunBatchAsync("Processing", new[] { "A" }, item => item, (_, _) => Task.FromResult(DecisionType.Continue),
                write, prepare: _ => Task.FromResult(DecisionType.Cancel));

            Assert.Equal(["begin", "show", "complete:Canceled", "end"], engine.Events);
        }

        [Fact]
        public async Task Batch_PrepareThatContinues_RunsFirst_AndAfterItemsRunsLastBeforeDone()
        {
            RecordingEngine engine = new();
            (_, var write) = Transcript();

            await engine.RunBatchAsync("Processing", new[] { "A" }, item => item, (item, _) =>
            {
                engine.Events.Add("item " + item);
                return Task.FromResult(DecisionType.Continue);
            }, write, prepare: _ =>
            {
                engine.Events.Add("prepare");
                return Task.FromResult(DecisionType.Continue);
            }, afterItems: () => engine.Events.Add("after"));

            Assert.Equal(["begin", "show", "prepare", "item A", "after", "complete:Done", "end"], engine.Events);
        }

        [Fact]
        public async Task Batch_AfterItemsDoesNotRun_WhenTheBatchWasCanceled()
        {
            RecordingEngine engine = new();
            (_, var write) = Transcript();
            bool after = false;

            await engine.RunBatchAsync("Processing", new[] { "A" }, item => item, (_, _) => Task.FromResult(DecisionType.Cancel), write, afterItems: () => after = true);

            Assert.False(after);
            Assert.Contains("complete:Canceled", engine.Events);
        }

        [Fact]
        public async Task Batch_WithNothingToDo_LogsTheMessage_WhenOneIsGiven()
        {
            RecordingEngine engine = new();
            (List<string> log, var write) = Transcript();

            await engine.RunBatchAsync("Processing", Array.Empty<string>(), item => item, (_, _) => Task.FromResult(DecisionType.Continue), write, emptyMessage: "Nothing to process");

            Assert.Equal(["Nothing to process"], log);
            Assert.Equal(["begin", "end"], engine.Events);
        }

        [Fact]
        public async Task BatchWithinOperation_UsesTheGateItsCallerAlreadyHolds()
        {
            RecordingEngine engine = new() { Busy = true };
            (_, var write) = Transcript();
            List<string> seen = [];

            await engine.RunBatchWithinOperationAsync("Processing Selected Movie Files", new[] { "A" }, item => item, (item, _) =>
            {
                seen.Add(item);
                return Task.FromResult(DecisionType.Continue);
            }, write);

            Assert.Equal(["A"], seen);
            Assert.Equal(["show", "complete:Done"], engine.Events);
            Assert.True(engine.Busy, "the caller's gate must be left for the caller to release");
        }

        [Fact]
        public async Task ForEachItem_ACancelDecision_IsReturnedForTheCallerToAnnounce()
        {
            RecordingEngine engine = new();
            (_, var write) = Transcript();
            AsyncOperation thread = new("Processing");

            DecisionType result = await engine.ForEachItemAsync(thread, new[] { "A", "B" }, item => item, (item, _) =>
                Task.FromResult(item == "A" ? DecisionType.Cancel : DecisionType.Continue), write);

            Assert.Equal(DecisionType.Cancel, result);
            Assert.Empty(engine.Events);
        }

        [Fact]
        public async Task ForEachItem_WhenTheRunWasCanceled_StopsByThrowing()
        {
            RecordingEngine engine = new();
            (_, var write) = Transcript();
            AsyncOperation thread = new("Processing");
            thread.Cts.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                engine.ForEachItemAsync(thread, new[] { "A" }, item => item, (_, _) => Task.FromResult(DecisionType.Continue), write));
        }

        [Fact]
        public void ExclusiveSync_HoldsTheGateForTheBody_AndReleasesItWhenTheBodyFails()
        {
            RecordingEngine engine = new();

            Assert.Throws<InvalidOperationException>(() => engine.RunExclusive(() =>
            {
                Assert.True(engine.Busy);
                throw new InvalidOperationException("boom");
            }));

            Assert.False(engine.Busy);
            Assert.Equal(["begin", "end"], engine.Events);
        }

        [Fact]
        public void ExclusiveSync_WhenBusy_DoesNotRunTheBody()
        {
            RecordingEngine engine = new() { Busy = true };
            bool ran = false;

            engine.RunExclusive(() => ran = true);

            Assert.False(ran);
            Assert.Empty(engine.Events);
        }
    }
}
