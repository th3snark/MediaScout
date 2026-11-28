using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MediaScout.Helpers;

namespace MediaScout.Services
{
    /// <summary>
    /// The run-an-operation pattern every Fetch / Strip / Process command used to repeat: take the busy gate, show the cancel
    /// bar, create the <see cref="AsyncOperation"/>, loop over the items (honouring Cancel, Pause and skip-current-item),
    /// then complete the operation and release the gate. A command supplies only what happens to one item.
    /// </summary>
    public static class OperationRunner
    {
        /// <summary>
        /// Holds the busy gate for the duration of <paramref name="body"/> (and does nothing if another operation already has it).
        /// For work that sets up its own thread - or runs inside one - instead of using the single / batch runners below.
        /// </summary>
        public static async Task RunExclusiveAsync(this IOperationsEngine engine, Func<Task> body)
        {
            if (!engine.TryBeginOperation())
            {
                return;
            }

            try
            {
                await body();
            }
            finally
            {
                engine.EndOperation();
            }
        }

        /// <summary>The synchronous form of <see cref="RunExclusiveAsync"/>.</summary>
        public static void RunExclusive(this IOperationsEngine engine, Action body)
        {
            if (!engine.TryBeginOperation())
            {
                return;
            }

            try
            {
                body();
            }
            finally
            {
                engine.EndOperation();
            }
        }

        /// <summary>
        /// Runs one item as an operation. <paramref name="body"/> does the work and returns how it ended; Cancel is announced as
        /// "Canceled", anything else as "Done". A cancel that the user asked for (Cancel / Cancel All) has already been
        /// announced and cleaned up by the engine, so the exception it raises is not reported again.
        /// </summary>
        /// <param name="beforeStart">Runs once the gate is taken and before the cancel bar shows (set the transcript context here).</param>
        public static Task RunSingleAsync(
            this IOperationsEngine engine,
            string name,
            Func<AsyncOperation, Task<DecisionType>> body,
            Action? beforeStart = null) =>
            engine.RunExclusiveAsync(async () =>
            {
                beforeStart?.Invoke();
                engine.ShowCancelButtons();

                AsyncOperation thread = new(name);
                engine.Threads.Add(thread);

                try
                {
                    DecisionType decision = await body(thread);
                    engine.CompleteOperation(thread, decision == DecisionType.Cancel ? "Canceled" : "Done", true);
                }
                catch (OperationCanceledException) when (thread.IsCancellationRequested)
                {
                    // CancelOperation/AbortAllThreads already announced this and cleaned up the thread list.
                }
                catch (Exception ex)
                {
                    engine.ReportOperationException(thread, ex);
                }
            });

        /// <summary>Like the decision-returning <c>RunSingleAsync</c> for work that has no Skip/Cancel outcome of its own; it ends the run by throwing when Cancel was pressed.</summary>
        public static Task RunSingleAsync(this IOperationsEngine engine, string name, Func<AsyncOperation, Task> body, Action? beforeStart = null) =>
            engine.RunSingleAsync(name, async thread =>
            {
                await body(thread);
                return DecisionType.Continue;
            }, beforeStart);

        /// <summary>
        /// Walks <paramref name="items"/> on an existing <paramref name="thread"/>: stops (by throwing, as Cancel does everywhere
        /// else) once Cancel was pressed, waits while paused, and gives each item its own cancellable scope so "skip current item"
        /// abandons just that one. A Skip decision is logged and the walk carries on. Returns Cancel if an item asked to cancel the
        /// whole run (the caller announces it), otherwise Continue.
        /// </summary>
        /// <param name="describe">The item's name for the "Skipped" lines.</param>
        /// <param name="log">Writes a transcript line (the caller owns the transcript context).</param>
        /// <param name="onItemStart">Called as each item begins, after any pause (set the transcript context here).</param>
        /// <param name="reportProgress">Counts each finished item towards the taskbar progress bar.</param>
        public static async Task<DecisionType> ForEachItemAsync<T>(
            this IOperationsEngine engine,
            AsyncOperation thread,
            IReadOnlyCollection<T> items,
            Func<T, string?> describe,
            Func<T, AsyncOperation, Task<DecisionType>> body,
            Action<string, MediaScoutMessage.MessageType> log,
            Action<T>? onItemStart = null,
            bool reportProgress = false)
        {
            // A snapshot, so a handler that changes the list while an item is handled cannot break the loop.
            T[] snapshot = [.. items];

            if (reportProgress)
            {
                engine.MaxValue += snapshot.Length;
            }

            foreach (T item in snapshot)
            {
                thread.Cts.Token.ThrowIfCancellationRequested();
                await thread.WaitIfPausedAsync();
                thread.BeginItem();
                onItemStart?.Invoke(item);

                try
                {
                    DecisionType decision = await body(item, thread);
                    if (decision == DecisionType.Skip)
                    {
                        log(String.Format("Skipped \"{0}\"", describe(item)), MediaScoutMessage.MessageType.Warning);
                    }
                    else if (decision == DecisionType.Cancel)
                    {
                        return DecisionType.Cancel;
                    }
                }
                catch (OperationCanceledException) when (!thread.IsCancellationRequested)
                {
                    log(String.Format("Skipped (Canceled): \"{0}\"", describe(item)), MediaScoutMessage.MessageType.Warning);
                }

                if (reportProgress)
                {
                    engine.SetTaskbarProgressValue(++engine.CurrentValue);
                }
            }

            return DecisionType.Continue;
        }

        /// <summary>
        /// Runs a batch as an operation: <paramref name="body"/> is called for each item in turn (see
        /// <see cref="ForEachItemAsync{T}"/>). A Cancel decision ends the batch as "Canceled", otherwise it ends as "Done".
        /// </summary>
        /// <param name="prepare">
        /// Runs once before the first item, for work the whole batch shares (such as matching the show once). Continue goes on,
        /// Skip ends the run without touching any item (log why), Cancel ends it as "Canceled".
        /// </param>
        /// <param name="afterItems">Runs once after the last item, when the batch was not canceled.</param>
        /// <param name="beforeStart">Runs once the gate is taken and before the cancel bar shows.</param>
        /// <param name="emptyMessage">When set and there are no items, logs this warning and ends without starting an operation.</param>
        public static Task RunBatchAsync<T>(
            this IOperationsEngine engine,
            string name,
            IReadOnlyCollection<T> items,
            Func<T, string?> describe,
            Func<T, AsyncOperation, Task<DecisionType>> body,
            Action<string, MediaScoutMessage.MessageType> log,
            Action<T>? onItemStart = null,
            Action? beforeStart = null,
            bool reportProgress = false,
            Func<AsyncOperation, Task<DecisionType>>? prepare = null,
            Action? afterItems = null,
            string? emptyMessage = null) =>
            engine.RunExclusiveAsync(() => engine.RunBatchWithinOperationAsync(name, items, describe, body, log, onItemStart, beforeStart, reportProgress, prepare, afterItems, emptyMessage));

        /// <summary>
        /// <see cref="RunBatchAsync{T}"/> for a caller that already holds the busy gate (a batch that is one step of a bigger
        /// operation): it gets its own thread and announces its own completion, but does not take or release the gate.
        /// </summary>
        public static async Task RunBatchWithinOperationAsync<T>(
            this IOperationsEngine engine,
            string name,
            IReadOnlyCollection<T> items,
            Func<T, string?> describe,
            Func<T, AsyncOperation, Task<DecisionType>> body,
            Action<string, MediaScoutMessage.MessageType> log,
            Action<T>? onItemStart = null,
            Action? beforeStart = null,
            bool reportProgress = false,
            Func<AsyncOperation, Task<DecisionType>>? prepare = null,
            Action? afterItems = null,
            string? emptyMessage = null)
        {
            if (emptyMessage != null && items.Count == 0)
            {
                log(emptyMessage, MediaScoutMessage.MessageType.Warning);
                return;
            }

            beforeStart?.Invoke();
            engine.ShowCancelButtons();

            AsyncOperation thread = new(name);
            engine.Threads.Add(thread);

            try
            {
                log(String.Format("{0} - {1} item(s)", thread.Name, items.Count), MediaScoutMessage.MessageType.Task);

                if (prepare != null)
                {
                    DecisionType prepared = await prepare(thread);
                    if (prepared != DecisionType.Continue)
                    {
                        engine.CompleteOperation(thread, prepared == DecisionType.Cancel ? "Canceled" : "Done", true);
                        return;
                    }
                }

                if (await engine.ForEachItemAsync(thread, items, describe, body, log, onItemStart, reportProgress) == DecisionType.Cancel)
                {
                    engine.CompleteOperation(thread, "Canceled", true);
                    return;
                }

                afterItems?.Invoke();
                engine.CompleteOperation(thread, "Done", true);
            }
            catch (OperationCanceledException)
            {
                // CancelOperation/AbortAllThreads already announced this and cleaned up the thread list.
            }
            catch (Exception ex)
            {
                engine.ReportOperationException(thread, ex);
            }
        }

        /// <summary>Like the decision-returning <c>RunBatchAsync</c> for work that has no Skip/Cancel outcome of its own.</summary>
        public static Task RunBatchAsync<T>(
            this IOperationsEngine engine,
            string name,
            IReadOnlyCollection<T> items,
            Func<T, string?> describe,
            Func<T, AsyncOperation, Task> body,
            Action<string, MediaScoutMessage.MessageType> log,
            Action<T>? onItemStart = null,
            Action? beforeStart = null,
            bool reportProgress = false) =>
            engine.RunBatchAsync(name, items, describe, async (item, thread) =>
            {
                await body(item, thread);
                return DecisionType.Continue;
            }, log, onItemStart, beforeStart, reportProgress);
    }
}
