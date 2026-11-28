using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Shell;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Helpers;
using MediaScout.Messages;
using MediaScout.Models;
using MediaScout.ViewModels;

namespace MediaScout.Services
{
    public sealed class OperationsEngine : IOperationsEngine
    {
        private readonly JumpList? _jumplist;
        private readonly OperationBarViewModel _bar;
        private readonly IMessenger _messenger;
        private JumpTask _jumpPause = null!;
        private JumpTask _jumpCancel = null!;
        private JumpTask _jumpCancelAll = null!;
        private JumpTask _jumpOperationsSeparator = null!;

        public Collection<AsyncOperation> Threads { get; } = [];

        public int MaxValue { get; set; }

        public int CurrentValue { get; set; }

        public bool IsBusy { get; private set; }

        public event Action<bool>? BusyChanged;

        public event Action<AsyncOperation?, string?, bool>? OperationCompleted;

        public OperationsEngine(MediaScoutApp mediaScoutApp, OperationBarViewModel bar, IMessenger messenger)
            : this(mediaScoutApp.Jumplist, bar, messenger)
        {
        }

        // The jump list is optional so the engine can run without an application behind it (the unit tests do). The container
        // cannot supply a JumpList, so it always uses the constructor above.
        public OperationsEngine(JumpList? jumplist, OperationBarViewModel bar, IMessenger messenger)
        {
            _jumplist = jumplist;
            _bar = bar;
            _messenger = messenger;
        }

        public bool TryBeginOperation()
        {
            if (IsBusy)
            {
                return false;
            }

            IsBusy = true;
            BusyChanged?.Invoke(true);
            return true;
        }

        public void EndOperation()
        {
            IsBusy = false;
            BusyChanged?.Invoke(false);
        }

        private void Message(string text, MediaScoutMessage.MessageType type) =>
            _messenger.Send(new TranscriptLineMessage(text, type, TranscriptContext.None));

        public void AbortAllThreads()
        {
            if (Threads.Count > 0)
            {
                foreach (AsyncOperation thread in Threads)
                {
                    thread.Cts.Cancel();
                }
                Threads.Clear();
                Complete(null, MediaScoutMessage.ControlMessages.AllOperationsAborted, true);
            }
        }

        public void CancelOperation(AsyncOperation? thread)
        {
            if (thread == null && Threads.Count > 0)
            {
                thread = Threads[Threads.Count - 1];
            }

            Complete(thread, MediaScoutMessage.ControlMessages.OperationAborted, true);
        }

        public void CancelCurrentItem(AsyncOperation? thread)
        {
            if (thread == null && Threads.Count > 0)
            {
                thread = Threads[Threads.Count - 1];
            }

            if (thread == null)
            {
                return;
            }

            if (thread.IsBatchOperation)
            {
                // Skip just the current item - the batch keeps running, so no
                // completion here (that would tear down Threads/hide the cancel bar, which
                // CancelOperation/AbortAllThreads already do for a full stop).
                thread.CancelCurrentItem();
            }
            else
            {
                // Not a batch - there's no "current item" separate from the whole operation, so
                // fall back to the existing full-cancel path unchanged.
                CancelOperation(thread);
            }
        }

        // Cancel (CancelOperation/AbortAllThreads) works by cancelling an AsyncOperation's Cts,
        // which unblocks any WaitIfPaused()/WaitIfPausedAsync() call with an
        // OperationCanceledException - an expected, user-initiated outcome, not a real failure.
        // Every operation's outer catch (Exception ex) block routes through here instead of
        // unconditionally reporting "Error" so a cancel-while-paused reads as "Canceled"
        // (matching the DecisionType.Cancel path used elsewhere) rather than a misleading red
        // error line.
        public void ReportOperationException(AsyncOperation thread, Exception ex)
        {
            if (ex is OperationCanceledException)
            {
                Complete(thread, "Canceled", true);
            }
            else
            {
                Message(ex.Message, MediaScoutMessage.MessageType.Error);
                Complete(thread, "Error", true);
            }
        }

        // Lets a caller outside the engine (the list ViewModels' Reload commands) signal a
        // self-initiated completion through the same path AbortAllThreads/CancelOperation use.
        public void CompleteOperation(AsyncOperation thread, string reason, bool reset)
        {
            Complete(thread, reason, reset);
        }

        // Everything that happens when an operation ends: its token is cancelled (releasing anything still waiting on
        // it) and it leaves the thread list; once the last one is gone (and the caller asked for a reset) the cancel bar
        // and progress are put away; and the outcome is written to the transcript. OperationCompleted lets a view
        // model or the window tidy up anything of its own that was tied to that operation (the "Loading ..." flags).
        private void Complete(AsyncOperation? thread, string? reason, bool reset)
        {
            if (thread != null)
            {
                thread.Cts.Cancel();
                Threads.Remove(thread);
            }

            OperationCompleted?.Invoke(thread, reason, reset);

            if (reset && Threads.Count == 0)
            {
                HideCancelButtons();
                MaxValue = 0;
                CurrentValue = 0;
                _bar.ProgressState = TaskbarItemProgressState.None;
            }

            if (reason != null)
            {
                bool isInterruption = reason == MediaScoutMessage.ControlMessages.OperationAborted
                    || reason == MediaScoutMessage.ControlMessages.AllOperationsAborted;
                MediaScoutMessage.MessageType messageType = reason switch
                {
                    _ when isInterruption => MediaScoutMessage.MessageType.Interruption,
                    "Error" => MediaScoutMessage.MessageType.Error,
                    "Canceled" => MediaScoutMessage.MessageType.Warning,
                    _ => MediaScoutMessage.MessageType.Task, // "Done", reload counts, "All Posters/Images Downloaded"
                };

                if (thread != null && thread.Name != null)
                {
                    string text = isInterruption
                        ? String.Format("{0}: {1}", reason, thread.Name)
                        : String.Format("{0}: {1}", thread.Name, reason);
                    Message(text, messageType);
                }
                else
                {
                    Message(reason, messageType);
                }
            }
        }

        public void SetCancelButtons()
        {
            _jumpPause = new JumpTask
            {
                ApplicationPath = Environment.ProcessPath,
                Arguments = "/Pause:",
                IconResourcePath = Path.Combine(AppContext.BaseDirectory, "Resources", "Icon", "pause.ico"),
                IconResourceIndex = 0,
                Title = "Pause",
                Description = "Pause All Operations"
            };

            _jumpCancel = new JumpTask
            {
                ApplicationPath = Environment.ProcessPath,
                Arguments = "/Cancel:",
                IconResourcePath = Path.Combine(AppContext.BaseDirectory, "Resources", "Icon", "cancel.ico"),
                IconResourceIndex = 0,
                Title = "Cancel",
                Description = "Skip Current Item"
            };

            _jumpCancelAll = new JumpTask
            {
                ApplicationPath = Environment.ProcessPath,
                Arguments = "/CancelAll:",
                IconResourcePath = Path.Combine(AppContext.BaseDirectory, "Resources", "Icon", "cancel-all.ico"),
                IconResourceIndex = 0,
                Title = "Cancel All",
                Description = "Cancels All Operation"
            };

            _jumpOperationsSeparator = new JumpTask();
        }

        public void ShowCancelButtons()
        {
            _bar.IsVisible = true;
            if (_jumplist != null && !_jumplist.JumpItems.Contains(_jumpOperationsSeparator))
            {
                List<JumpItem> jumplistitems =
                [
                    _jumpPause,
                    _jumpCancel,
                    _jumpCancelAll,
                    _jumpOperationsSeparator
                ];

                _jumplist.JumpItems.InsertRange(0, jumplistitems);
                _jumplist.Apply();
            }
        }

        public void HideCancelButtons()
        {
            _bar.IsVisible = false;
            if (_jumplist != null && _jumplist.JumpItems.Contains(_jumpOperationsSeparator))
            {
                _jumplist.JumpItems.Remove(_jumpOperationsSeparator);
                _jumplist.JumpItems.Remove(_jumpPause);
                _jumplist.JumpItems.Remove(_jumpCancel);
                _jumplist.JumpItems.Remove(_jumpCancelAll);
                _jumplist.Apply();
            }

            _bar.IsPaused = false;
            if (_jumpPause != null)
            {
                _jumpPause.Title = "Pause";
                _jumpPause.Description = "Pause All Operations";
                _jumpPause.Arguments = "/Pause:";
                _jumpPause.IconResourcePath = Path.Combine(AppContext.BaseDirectory, "Resources", "Icon", "pause.ico");
            }
        }

        public void TogglePause()
        {
            if (!_bar.IsPaused)
            {
                _bar.IsPaused = true;
                foreach (AsyncOperation thread in Threads)
                {
                    thread.PauseGate.Reset();
                }

                SetTaskbarProgressStatus(TaskbarItemProgressState.Paused);
                Message(MediaScoutMessage.ControlMessages.AllOperationsPaused, MediaScoutMessage.MessageType.Interruption);

                if (_jumpPause != null)
                {
                    _jumpPause.Title = "Resume";
                    _jumpPause.Description = "Resume All Operations";
                    _jumpPause.IconResourcePath = Path.Combine(AppContext.BaseDirectory, "Resources", "Icon", "resume.ico");
                }
            }
            else
            {
                _bar.IsPaused = false;
                foreach (AsyncOperation thread in Threads)
                {
                    thread.PauseGate.Set();
                }

                SetTaskbarProgressStatus(TaskbarItemProgressState.Normal);
                Message(MediaScoutMessage.ControlMessages.AllOperationsResumed, MediaScoutMessage.MessageType.Interruption);

                if (_jumpPause != null)
                {
                    _jumpPause.Title = "Pause";
                    _jumpPause.Description = "Pause All Operations";
                    _jumpPause.IconResourcePath = Path.Combine(AppContext.BaseDirectory, "Resources", "Icon", "pause.ico");
                }
            }

            _jumplist?.Apply();
        }

        // Safe from any thread (the directory scans in LoadTVShows/LoadMovies call these from a Task.Run): the window picks the
        // change up through the bar's PropertyChanged and applies it on its own thread.
        public void SetTaskbarProgressStatus(TaskbarItemProgressState state)
        {
            _bar.ProgressState = state;
        }

        public void SetTaskbarProgressValue(int value)
        {
            if (value != MaxValue)
            {
                if (_bar.ProgressState != TaskbarItemProgressState.Normal)
                {
                    _bar.ProgressState = TaskbarItemProgressState.Normal;
                }

                _bar.ProgressValue = (double)value / MaxValue;
            }
            else
            {
                _bar.ProgressState = TaskbarItemProgressState.None;
            }
        }
    }
}
