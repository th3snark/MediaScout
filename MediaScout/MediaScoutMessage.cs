using MediaScout.Models;

namespace MediaScout
{
    public class MediaScoutMessage
    {
        public delegate void Message(string message, MessageType messageType, TranscriptContext? context);

        public enum MessageType
        {
            Task = 0,
            TaskResult = 1,
            TaskError = 2,
            Error = 3,
            FatalError = 4,
            Interruption = 5,
            Warning = 6,
            TaskWarning = 7
        }

        public static class ControlMessages
        {
            public const string AllOperationsPaused = "All Operations Paused";
            public const string AllOperationsResumed = "All Operations Resumed";
            public const string AllOperationsAborted = "All Operations Aborted";
            public const string OperationAborted = "Operation Aborted";
        }
    }
}
