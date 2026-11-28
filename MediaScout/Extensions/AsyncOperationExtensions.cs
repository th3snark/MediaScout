using System.Threading.Tasks;
using MediaScout.Helpers;

namespace MediaScout.Extensions
{
    public static class AsyncOperationExtensions
    {
        /// <summary>
        /// For the loops that process one item after another: waits while the operation is paused, and says whether the current
        /// item was cancelled, so the loop should stop. A null operation (nothing to pause or cancel) never stops.
        /// </summary>
        public static async Task<bool> StopRequestedAsync(this AsyncOperation? operation)
        {
            if (operation == null)
            {
                return false;
            }

            if (operation.IsCurrentItemCancellationRequested)
            {
                return true;
            }

            await operation.WaitIfPausedAsync();
            return false;
        }
    }
}
