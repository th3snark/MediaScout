using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaScout.Enums;
using MediaScout.Models;
using MediaScout.Services;

namespace MediaScout.ViewModels
{
    public partial class TranscriptViewModel : ObservableObject
    {
        private readonly IDialogService _dialogService;

        public TranscriptViewModel(IDialogService dialogService)
        {
            _dialogService = dialogService;
            EntriesView = CollectionViewSource.GetDefaultView(Entries);
            EntriesView.Filter = FilterEntry;
        }

        public ObservableCollection<TranscriptEntry> Entries { get; } = [];

        // The DataGrid binds to this (not Entries directly) so the "Errors only" toggle can filter
        // without touching the underlying collection - Entries always holds the full history.
        public ICollectionView EntriesView { get; }

        public event EventHandler<TranscriptEntry>? MessageAppended;
        public event EventHandler? Cleared;
        public event EventHandler<TranscriptEntry>? NavigatedToEntry;

        // Two-way bound to the DataGrid's SelectedItem - shared "current position" for manual
        // row selection and for NextError/PreviousError to start cycling from.
        [ObservableProperty]
        public partial TranscriptEntry? SelectedEntry { get; set; }

        [ObservableProperty]
        public partial bool ShowErrors { get; set; } = true;

        [ObservableProperty]
        public partial bool ShowWarnings { get; set; } = true;

        [ObservableProperty]
        public partial bool ShowMessages { get; set; } = true;

        partial void OnShowErrorsChanged(bool value) => EntriesView.Refresh();
        partial void OnShowWarningsChanged(bool value) => EntriesView.Refresh();
        partial void OnShowMessagesChanged(bool value) => EntriesView.Refresh();

        // Live per-severity counts shown on the filter buttons - reflect the full, unfiltered
        // history (like Visual Studio's Error List), so they never change when a toggle is
        // flipped, only when a row is actually added/promoted/cleared. Maintained incrementally
        // rather than recomputed with a LINQ Count() scan per append, since a single Process/Fetch/
        // Strip run can append hundreds to low-thousands of rows in a tight burst.
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(NextErrorCommand))]
        [NotifyCanExecuteChangedFor(nameof(PreviousErrorCommand))]
        public partial int ErrorCount { get; set; }

        [ObservableProperty]
        public partial int WarningCount { get; set; }

        [ObservableProperty]
        public partial int MessageCount { get; set; }

        private void AdjustCount(TranscriptSeverity severity, int delta)
        {
            switch (severity)
            {
                case TranscriptSeverity.Error: ErrorCount += delta; break;
                case TranscriptSeverity.Warning: WarningCount += delta; break;
                default: MessageCount += delta; break;
            }
        }

        private bool FilterEntry(object obj) => ((TranscriptEntry)obj).Severity switch
        {
            TranscriptSeverity.Error => ShowErrors,
            TranscriptSeverity.Warning => ShowWarnings,
            _ => ShowMessages,
        };

        // True from a Task line until whatever is written next, so a TaskResult / TaskError / TaskWarning that follows it
        // lands on the same row instead of adding one.
        private bool _awaitingResult;

        /// <summary>
        /// Writes one message from an operation. Indentation and timestamp are not baked into the text - the entry captures
        /// the context and time structurally, and the panel renders or exports them when it binds or saves.
        /// </summary>
        public void AddMessage(string text, MediaScoutMessage.MessageType messageType, TranscriptContext? context = null)
        {
            switch (messageType)
            {
                case MediaScoutMessage.MessageType.Task:
                    AppendLine(text, messageType, context);
                    _awaitingResult = true;
                    break;

                case MediaScoutMessage.MessageType.TaskResult:
                    // A TaskResult replies to the Task line just written above it. If nothing is currently awaiting a
                    // result (e.g. an unrelated Interruption message landed in between, such as a late "Done" arriving
                    // after "All Operations Paused"), it no longer has a line to reply to and carries no useful
                    // information on its own - drop it rather than append onto an unrelated line or show a floating line.
                    if (_awaitingResult)
                    {
                        AppendToLastLine(String.Format(": {0}", text));
                    }
                    _awaitingResult = false;
                    break;

                case MediaScoutMessage.MessageType.TaskError:
                    // Same "reply to the last Task" logic as TaskResult, but an error is worth surfacing even when
                    // orphaned, so it still gets its own line instead of being dropped. Either way, the row ends up
                    // promoted to TaskError so it is bucketed as an Error for the Errors-only filter and jump-to-error,
                    // even if it started out as a Task line.
                    if (_awaitingResult)
                    {
                        AppendToLastLine(String.Format(": {0}", text), promoteTo: MediaScoutMessage.MessageType.TaskError);
                    }
                    else
                    {
                        AppendLine(text, messageType, context);
                    }
                    _awaitingResult = false;
                    break;

                case MediaScoutMessage.MessageType.TaskWarning:
                    // Same reply-and-promote mechanic as TaskError, but for a degrade-and-continue condition (e.g. a
                    // technical-info probe failure) rather than a hard failure - the row is promoted to TaskWarning so it
                    // is bucketed as a Warning, not an Error.
                    if (_awaitingResult)
                    {
                        AppendToLastLine(String.Format(": {0}", text), promoteTo: MediaScoutMessage.MessageType.TaskWarning);
                    }
                    else
                    {
                        AppendLine(text, messageType, context);
                    }
                    _awaitingResult = false;
                    break;

                case MediaScoutMessage.MessageType.Error:
                case MediaScoutMessage.MessageType.FatalError:
                case MediaScoutMessage.MessageType.Interruption:
                case MediaScoutMessage.MessageType.Warning:
                    AppendLine(text, messageType, context);
                    _awaitingResult = false;
                    break;
            }
        }

        public void AppendLine(string text, MediaScoutMessage.MessageType messageType, TranscriptContext? context = null)
        {
            var entry = new TranscriptEntry
            {
                Timestamp = DateTime.Now,
                Context = context ?? TranscriptContext.None,
                Text = text,
                MessageType = messageType,
            };
            Entries.Add(entry);
            AdjustCount(entry.Severity, +1);
            MessageAppended?.Invoke(this, entry);
        }

        // Appends onto the end of the most recently added entry (no new row) - used when a
        // TaskResult/TaskError is replying to the Task line just written (see AddMessage). promoteTo lets the reply upgrade the row's MessageType/Severity in place
        // (e.g. a Task line that turned out to end in an error becomes filterable as an Error) even
        // though the row started out as ordinary Task chatter - when that happens, the row's count
        // bucket has to move too, since no Add/Remove occurs for the collection to do it for us.
        public void AppendToLastLine(string suffix, MediaScoutMessage.MessageType? promoteTo = null)
        {
            TranscriptEntry last = Entries[^1];
            last.Text += suffix;
            if (promoteTo is { } messageType)
            {
                TranscriptSeverity oldSeverity = last.Severity;
                last.MessageType = messageType;
                if (last.Severity != oldSeverity)
                {
                    AdjustCount(oldSeverity, -1);
                    AdjustCount(last.Severity, +1);
                }
            }
            MessageAppended?.Invoke(this, last);
        }

        // Flat shape mirroring the DataGrid's own columns (Time, Severity, Type, Item, Season,
        // SeasonTitle, Episode, EpisodeTitle, Folder, File, Text) - the single source of truth both
        // the plain-text Save export (FormatLine) and the JSON Copy/Copy Row export (BuildJson/
        // BuildRowJson) build from, so the MediaType -> "Movie"/"TV Show" mapping and column
        // selection only live in one place.
        private sealed record TranscriptEntryJson(string Time, string Severity, string Type, string? Item, int? Season, string? SeasonTitle, int? Episode, string? EpisodeTitle, string? Folder, string? File, string Text);

        private static TranscriptEntryJson ToJsonModel(TranscriptEntry entry)
        {
            TranscriptContext context = entry.Context;
            string type = context.MediaType switch
            {
                TranscriptMediaType.Movie => "Movie",
                TranscriptMediaType.TVShow => "TV Show",
                _ => string.Empty,
            };

            return new TranscriptEntryJson(entry.Timestamp.ToString("HH:mm:ss.fff"), entry.Severity.ToString(), type,
                context.ItemName, context.Season, context.SeasonTitle, context.Episode, context.EpisodeTitle, context.FolderPath, context.FileName, entry.Text);
        }

        // The Tab Delimited export builder - reachable from Copy, Copy Row (single-line via
        // FormatLine), and Save, whichever the Settings > Transcript > Export Format setting
        // currently selects (see GetExportFormat/BuildExportText below). Header row instead of
        // reproducing the grid's old Level-based indentation, see TranscriptEntry/TranscriptPanel.xaml
        // for why indentation-as-context was dropped entirely. Unlike the grid, this always includes
        // every column regardless of the grid's own Show Columns/hidden-by-default state - an
        // exported transcript is a one-shot snapshot, not a live view a column-visibility preference
        // should shrink.
        private string BuildPlainText()
        {
            string header = string.Join("\t", "Time", "Severity", "Type", "Item", "Season", "Season Title", "Episode", "Episode Title", "Folder", "File", "Text");
            return string.Join(Environment.NewLine, new[] { header }.Concat(Entries.Select(FormatLine)));
        }

        private static string FormatLine(TranscriptEntry entry)
        {
            TranscriptEntryJson m = ToJsonModel(entry);
            string?[] fields = { m.Time, m.Severity, m.Type, m.Item, m.Season?.ToString(), m.SeasonTitle, m.Episode?.ToString(), m.EpisodeTitle, m.Folder, m.File, m.Text };
            return string.Join("\t", fields);
        }

        private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

        private static string BuildRowJson(TranscriptEntry entry) => JsonSerializer.Serialize(ToJsonModel(entry), JsonOptions);

        // Same "always the full unfiltered history" scope as BuildPlainText - neither export format
        // is meant to shrink with whatever the Show Columns/severity-filter toggles currently hide.
        private string BuildJson() => JsonSerializer.Serialize(Entries.Select(ToJsonModel), JsonOptions);

        // Settings > Transcript > Export Format is a plain string setting (see TranscriptDockMode for
        // the same pattern) so it can be edited/reset without a binary-compatible enum on disk -
        // parsed back here, falling back to TabDelimited (the shipped default) for any unset/unknown
        // value rather than throwing.
        private static TranscriptExportFormat GetExportFormat() =>
            Enum.TryParse(Properties.Settings.Default.TranscriptExportFormat, out TranscriptExportFormat format)
                ? format
                : TranscriptExportFormat.TabDelimited;

        // Shared by Copy and Save so they always agree on the full-history export - only the
        // destination (clipboard vs. file) and, for Save, the suggested filename/extension differ.
        private string BuildExportText() =>
            GetExportFormat() == TranscriptExportFormat.Json ? BuildJson() : BuildPlainText();

        private string BuildRowExportText(TranscriptEntry entry) =>
            GetExportFormat() == TranscriptExportFormat.Json ? BuildRowJson(entry) : FormatLine(entry);

        [RelayCommand]
        private void SaveTranscript()
        {
            TranscriptExportFormat format = GetExportFormat();
            string extension = format == TranscriptExportFormat.Json ? ".json" : ".txt";
            string filter = format == TranscriptExportFormat.Json
                ? "JSON Files|*.json|All Files|*.*"
                : "Text Files|*.txt|All Files|*.*";
            string suggestedFileName = String.Format("MediaScout-Transcript-{0:yyyy-MM-dd-HHmmss}{1}", DateTime.Now, extension);
            if (_dialogService.TryShowSaveFileDialog(suggestedFileName, filter, extension, out string? filePath))
            {
                try
                {
                    System.IO.File.WriteAllText(filePath!, BuildExportText());
                }
                catch (Exception ex)
                {
                    _dialogService.ShowError(ex.Message);
                }
            }
        }

        [RelayCommand]
        private void ClearTranscript()
        {
            if (_dialogService.ShowConfirmation(
                "This will permanently clear the transcript." + Environment.NewLine + Environment.NewLine +
                "If you want to keep a record of it, save or copy it first." + Environment.NewLine + Environment.NewLine +
                "Are you sure you want to clear the transcript?"))
            {
                Entries.Clear();
                ErrorCount = 0;
                WarningCount = 0;
                MessageCount = 0;
                _awaitingResult = false;
                Cleared?.Invoke(this, EventArgs.Empty);
            }
        }

        [RelayCommand]
        private void CopyTranscript()
        {
            try
            {
                Clipboard.SetText(BuildExportText());
            }
            catch (Exception ex)
            {
                _dialogService.ShowError(ex.Message);
            }
        }

        [RelayCommand]
        private void CopyRow(TranscriptEntry? entry)
        {
            if (entry == null)
            {
                return;
            }

            try
            {
                Clipboard.SetText(BuildRowExportText(entry));
            }
            catch (Exception ex)
            {
                _dialogService.ShowError(ex.Message);
            }
        }

        [RelayCommand(CanExecute = nameof(CanNavigateError))]
        private void NextError() => NavigateToError(forward: true);

        [RelayCommand(CanExecute = nameof(CanNavigateError))]
        private void PreviousError() => NavigateToError(forward: false);

        private bool CanNavigateError() => ErrorCount > 0;

        // Ctrl+End / Ctrl+Home. Like NavigateToError these walk EntriesView, so they respect the
        // Errors/Warnings/Messages filter toggles.
        [RelayCommand]
        private void GoToBottom() => GoToEnd(last: true);

        [RelayCommand]
        private void GoToTop() => GoToEnd(last: false);

        private void GoToEnd(bool last)
        {
            var entries = EntriesView.Cast<TranscriptEntry>();
            TranscriptEntry? target = last ? entries.LastOrDefault() : entries.FirstOrDefault();
            if (target == null)
            {
                return;
            }

            SelectedEntry = target;
            NavigatedToEntry?.Invoke(this, target);
        }

        // Cycles through EntriesView (not Entries) so this automatically respects the current
        // Errors/Warnings/Messages filter toggles - if Errors are hidden, the filtered view contains
        // none and navigation is a no-op, exactly like the toggle already hides them from the grid.
        private void NavigateToError(bool forward)
        {
            var errors = EntriesView.Cast<TranscriptEntry>().Where(e => e.Severity == TranscriptSeverity.Error).ToList();
            if (errors.Count == 0)
            {
                return;
            }

            int currentIndex = SelectedEntry != null ? errors.IndexOf(SelectedEntry) : -1;
            int nextIndex = forward
                ? (currentIndex < 0 ? 0 : (currentIndex + 1) % errors.Count)
                : (currentIndex < 0 ? errors.Count - 1 : (currentIndex - 1 + errors.Count) % errors.Count);

            SelectedEntry = errors[nextIndex];
            NavigatedToEntry?.Invoke(this, SelectedEntry);
        }
    }
}
