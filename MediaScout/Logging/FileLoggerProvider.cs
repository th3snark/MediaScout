using System;
using System.IO;
using System.Threading.Channels;
using System.Threading.Tasks;
using MediaScout.Helpers;
using Microsoft.Extensions.Logging;

namespace MediaScout.Logging
{
    /// <summary>
    /// Writes log entries to a daily-rolling text file under %APPDATA%\MediaScout\Logs, mirroring the
    /// %APPDATA%\MediaScout convention already used for Settings/Cache (survives a Velopack update -
    /// see SettingsBackupHelper). Writes are queued onto a Channel and drained by a single background
    /// task, so Log(...) never blocks its caller (including UI-thread transcript calls) on file I/O.
    /// </summary>
    public sealed class FileLoggerProvider : ILoggerProvider
    {
        private const int RetentionDays = 14;

        private readonly string _logDirectory;
        private readonly Channel<string> _channel;
        private readonly Task _writeLoopTask;

        public FileLoggerProvider()
        {
            _logDirectory = UserDataLocations.LogsFolder;
            Directory.CreateDirectory(_logDirectory);

            DeleteOldLogFiles();

            _channel = Channel.CreateUnbounded<string>(new UnboundedChannelOptions
            {
                SingleReader = true,
                SingleWriter = false,
            });

            _writeLoopTask = Task.Run(WriteLoopAsync);
        }

        public ILogger CreateLogger(string categoryName) => new FileLogger(categoryName, _channel.Writer);

        private void DeleteOldLogFiles()
        {
            DateTime cutoffUtc = DateTime.UtcNow.AddDays(-RetentionDays);

            foreach (string filePath in Directory.EnumerateFiles(_logDirectory, "mediascout-*.log"))
            {
                try
                {
                    if (File.GetLastWriteTimeUtc(filePath) < cutoffUtc)
                    {
                        File.Delete(filePath);
                    }
                }
                catch (IOException)
                {
                    // Another process/instance may be holding the file; leave it for next time.
                }
                catch (UnauthorizedAccessException)
                {
                    // Leave it for next time.
                }
            }
        }

        private async Task WriteLoopAsync()
        {
            string? currentDate = null;
            StreamWriter? writer = null;

            try
            {
                await foreach (string line in _channel.Reader.ReadAllAsync())
                {
                    string today = DateTime.Now.ToString("yyyy-MM-dd");
                    if (writer == null || today != currentDate)
                    {
                        writer?.Dispose();
                        string filePath = Path.Combine(_logDirectory, $"mediascout-{today}.log");
                        writer = new StreamWriter(filePath, append: true) { AutoFlush = true };
                        currentDate = today;
                    }

                    writer.WriteLine(line);
                }
            }
            finally
            {
                writer?.Dispose();
            }
        }

        public void Dispose()
        {
            _channel.Writer.TryComplete();
            _writeLoopTask.GetAwaiter().GetResult();
        }
    }
}
