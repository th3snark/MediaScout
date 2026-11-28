using System.Threading;
using System.Threading.Tasks;

namespace MediaScout.Helpers
{
    /// <summary>
    /// Tracks one cancellable/pausable async workflow, replacing the old per-Thread
    /// CancellationTokenSource/ManualResetEventSlim dictionaries (Thread.Abort/Suspend/Resume
    /// throw PlatformNotSupportedException on modern .NET, so cancellation and pause/resume
    /// are handled cooperatively instead). Each button-click handler creates one of these,
    /// awaits its work, then discards it - no dictionary lookups needed since the token/gate
    /// travel with the operation itself.
    /// </summary>
    public sealed class AsyncOperation
    {
        public string Name { get; }

        public CancellationTokenSource Cts { get; } = new CancellationTokenSource();

        public ManualResetEventSlim PauseGate { get; } = new ManualResetEventSlim(true);

        private CancellationTokenSource? _currentItemCts;

        public AsyncOperation(string name)
        {
            Name = name;
        }

        public bool IsCancellationRequested => Cts.Token.IsCancellationRequested;

        // Set once BeginItem() has ever been called - lets OperationsEngine tell a batch
        // operation (Cancel = skip current item) apart from a single-item operation (Cancel =
        // cancel the operation outright, same as today).
        public bool IsBatchOperation { get; private set; }

        // The token internal Scout checkpoints should observe: the current item's own scope once
        // a batch loop has called BeginItem(), otherwise falls back to the batch Cts - so a
        // single-item command sees no behavior change (CurrentItemToken == Cts.Token for it).
        public CancellationToken CurrentItemToken => _currentItemCts?.Token ?? Cts.Token;

        public bool IsCurrentItemCancellationRequested => CurrentItemToken.IsCancellationRequested;

        // Called once per iteration, at the top of every batch loop, so each item gets its own
        // cancellable scope linked to (and cancelled transitively by) the batch-level Cts.
        // Disposes the previous item's linked CTS first - safe, since the previous item's async
        // work has always already completed or thrown by the time the loop reaches here again -
        // so a long batch never accumulates undisposed CancellationTokenSource instances.
        public void BeginItem()
        {
            _currentItemCts?.Dispose();
            _currentItemCts = CancellationTokenSource.CreateLinkedTokenSource(Cts.Token);
            IsBatchOperation = true;
        }

        // Cancels only the current item's scope, letting the batch continue with the next item.
        // If BeginItem() was never called, there's no "current item" distinct from the whole
        // operation, so this cancels the batch Cts directly - preserving today's full-cancel
        // behavior for every non-batch (single-item) command.
        public void CancelCurrentItem()
        {
            if (_currentItemCts != null)
            {
                _currentItemCts.Cancel();
            }
            else
            {
                Cts.Cancel();
            }
        }

        public void WaitIfPaused()
        {
            PauseGate.Wait(CurrentItemToken);
        }

        public Task WaitIfPausedAsync()
        {
            if (PauseGate.IsSet) return Task.CompletedTask;
            return Task.Run(() => PauseGate.Wait(CurrentItemToken));
        }
    }
}
