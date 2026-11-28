using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace MediaScout.Models
{
    public enum TranscriptSeverity
    {
        Message,
        Warning,
        Error
    }

    // One row of the Transcript DataGrid (see TranscriptViewModel/TranscriptPanel). Timestamp/Context
    // are set once at creation and never change; Text/MessageType are mutable because
    // TranscriptViewModel.AppendToLastLine mutates the most recently added entry in place (a
    // TaskResult/TaskError "replying" to the Task line above it) rather than adding a new row -
    // ObservableObject/[ObservableProperty] make that mutation raise PropertyChanged so the bound
    // DataGrid cell updates without any collection Add/Remove.
    public partial class TranscriptEntry : ObservableObject
    {
        public DateTime Timestamp { get; init; }
        public TranscriptContext Context { get; init; } = TranscriptContext.None;

        [ObservableProperty]
        public partial string Text { get; set; } = string.Empty;

        [ObservableProperty]
        public partial MediaScoutMessage.MessageType MessageType { get; set; }

        public TranscriptSeverity Severity => SeverityFor(MessageType);

        partial void OnMessageTypeChanged(MediaScoutMessage.MessageType value) => OnPropertyChanged(nameof(Severity));

        private static TranscriptSeverity SeverityFor(MediaScoutMessage.MessageType messageType) => messageType switch
        {
            MediaScoutMessage.MessageType.TaskError => TranscriptSeverity.Error,
            MediaScoutMessage.MessageType.Error => TranscriptSeverity.Error,
            MediaScoutMessage.MessageType.FatalError => TranscriptSeverity.Error,
            MediaScoutMessage.MessageType.Interruption => TranscriptSeverity.Warning,
            MediaScoutMessage.MessageType.Warning => TranscriptSeverity.Warning,
            MediaScoutMessage.MessageType.TaskWarning => TranscriptSeverity.Warning,
            _ => TranscriptSeverity.Message, // Task, TaskResult
        };
    }
}
