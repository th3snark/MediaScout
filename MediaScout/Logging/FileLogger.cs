using System;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;

namespace MediaScout.Logging
{
    public sealed class FileLogger : ILogger
    {
        private readonly string _categoryName;
        private readonly ChannelWriter<string> _writer;

        public FileLogger(string categoryName, ChannelWriter<string> writer)
        {
            _categoryName = categoryName;
            _writer = writer;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel) || formatter == null)
            {
                return;
            }

            string message = formatter(state, exception);
            string levelText = LevelText(logLevel);
            string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{levelText}] {_categoryName}: {message}";

            if (exception != null)
            {
                line += Environment.NewLine + IndentLines(exception.ToString());
            }

            _writer.TryWrite(line);
        }

        private static string LevelText(LogLevel logLevel) => logLevel switch
        {
            LogLevel.Trace => "TRC",
            LogLevel.Debug => "DBG",
            LogLevel.Information => "INF",
            LogLevel.Warning => "WRN",
            LogLevel.Error => "ERR",
            LogLevel.Critical => "CRT",
            _ => "???",
        };

        private static string IndentLines(string text)
        {
            return "    " + text.Replace(Environment.NewLine, Environment.NewLine + "    ");
        }
    }
}
