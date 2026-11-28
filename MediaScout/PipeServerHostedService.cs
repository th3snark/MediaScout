using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MediaScout
{
    /// <summary>
    /// Accepts named-pipe connections from second-instance launches and forwards their
    /// command-line args to this instance's MainWindow, reproducing the old
    /// OnStartupNextInstance contract (MediaScoutApp.App_WakeUp + ProcessArgs(args, false)).
    /// Runs as a hosted service so its lifetime is tied to the Generic Host built in
    /// SingleInstanceManager.Main.
    /// </summary>
    public class PipeServerHostedService : IHostedService
    {
        private const string PipeName = "MediaScout-9F1B7B2E-4C0E-4A9A-9E90-6B1E8B9C2B3A-Pipe";

        private readonly MediaScoutApp _app;
        private readonly ILogger<PipeServerHostedService> _logger;
        private CancellationTokenSource? _cts;
        private Task? _acceptLoopTask;

        public PipeServerHostedService(MediaScoutApp app, ILogger<PipeServerHostedService> logger)
        {
            _app = app;
            _logger = logger;
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            _cts = new CancellationTokenSource();
            _acceptLoopTask = Task.Run(() => AcceptLoopAsync(_cts.Token));
            return Task.CompletedTask;
        }

        public async Task StopAsync(CancellationToken cancellationToken)
        {
            _cts?.Cancel();

            if (_acceptLoopTask != null)
            {
                try
                {
                    await _acceptLoopTask;
                }
                catch (OperationCanceledException)
                {
                    // Expected on shutdown.
                }
            }
        }

        private async Task AcceptLoopAsync(CancellationToken cancellationToken)
        {
            // Don't accept connections until MediaScoutApp.OnStartup has finished constructing
            // MyWindow - App_WakeUp/ProcessArgs would NullReferenceException if invoked earlier
            // (e.g. if a second launch races the first instance's own startup).
            try
            {
                await _app.WindowReady.Task.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    using (NamedPipeServerStream server = new(PipeName + MediaScout.Helpers.UserDataLocations.InstanceSuffix, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly))
                    {
                        await server.WaitForConnectionAsync(cancellationToken);

                        string message;
                        using (StreamReader reader = new(server, Encoding.UTF8))
                        {
                            message = await reader.ReadToEndAsync(cancellationToken);
                        }

                        string[] receivedArgs = message.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);

                        // Fire-and-forget by design - the accept loop doesn't wait for the UI
                        // thread to finish handling this connection before accepting the next one.
                        _ = _app.Dispatcher.BeginInvoke(new Action(() =>
                        {
                            _app.App_WakeUp();
                            _app.ProcessArgs(receivedArgs, false);
                        }));
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    // Keep listening across a transient pipe error so one bad connection
                    // attempt can't permanently break single-instance argument forwarding.
                    _logger.LogWarning(ex, "Single-instance pipe accept failed; retrying shortly.");

                    // Back off so a persistent failure (e.g. the pipe can't be created) can't spin the CPU.
                    try
                    {
                        await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                }
            }
        }
    }
}
