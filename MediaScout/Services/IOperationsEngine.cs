using System;
using System.Collections.ObjectModel;
using System.Windows.Shell;
using MediaScout.Helpers;

namespace MediaScout.Services
{
    /// <summary>
    /// Tracks in-flight AsyncOperations and the cancel/pause/taskbar-progress state that goes with
    /// them (published through OperationBarViewModel, which the window binds to) - the shared
    /// foundation that Reload/Fetch/Strip/Process all build on, normally used through OperationRunner.
    /// </summary>
    public interface IOperationsEngine
    {
        Collection<AsyncOperation> Threads { get; }

        int MaxValue { get; set; }

        int CurrentValue { get; set; }

        // Application-wide single-flight gate: only one Process/Fetch/Strip/Change-Poster-style
        // operation may run at a time, across both the Movie and TV Show panels, so a mutable
        // "current item" context field on shared singletons (MetadataSearchService,
        // ImagePickerService) is safe to read/write without cross-operation contamination.
        // Deliberately independent of Threads.Count - a single logical operation can register
        // several AsyncOperations sequentially (one per batch item) without ever wanting the gate
        // to release mid-batch.
        bool IsBusy { get; }

        event Action<bool>? BusyChanged;

        bool TryBeginOperation();

        void EndOperation();

        // Raised as an operation ends (its thread, the outcome text and whether the bar may be reset), after the thread has left
        // Threads - for a view model or the window to tidy up anything of its own tied to that operation.
        event Action<AsyncOperation?, string?, bool>? OperationCompleted;

        void AbortAllThreads();

        void CancelOperation(AsyncOperation? thread);

        // Skips just the current item of a batch operation, letting the batch continue with the
        // next item - falls back to CancelOperation's full-cancel behavior for a non-batch
        // (single-item) operation, since there's no "current item" distinct from the whole thing.
        void CancelCurrentItem(AsyncOperation? thread);

        void ReportOperationException(AsyncOperation thread, Exception ex);

        void CompleteOperation(AsyncOperation thread, string reason, bool reset);

        void SetCancelButtons();

        void ShowCancelButtons();

        void HideCancelButtons();

        void TogglePause();

        void SetTaskbarProgressStatus(TaskbarItemProgressState state);

        void SetTaskbarProgressValue(int value);
    }
}
