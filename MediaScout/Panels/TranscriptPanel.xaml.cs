using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MediaScout.Models;
using MediaScout.ViewModels;

namespace MediaScout.Panels
{
    public partial class TranscriptPanel : UserControl
    {
        // Right-click doesn't move DataGrid.SelectedItem (WPF only does that on left-click), so Copy
        // Row needs its own capture, mirroring MainWindow.xaml.cs's _selectedPerson/
        // ActorRow_PreviewMouseRightButtonDown pattern for the Actor/Crew list's own context menu.
        private TranscriptEntry? _rightClickedEntry;

        public TranscriptPanel()
        {
            InitializeComponent();
            DataContextChanged += TranscriptPanel_DataContextChanged;
        }

        private void TranscriptPanel_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.OldValue is TranscriptViewModel oldViewModel)
            {
                oldViewModel.MessageAppended -= TranscriptViewModel_MessageAppended;
                oldViewModel.Cleared -= TranscriptViewModel_Cleared;
                oldViewModel.NavigatedToEntry -= TranscriptViewModel_NavigatedToEntry;
            }

            if (e.NewValue is TranscriptViewModel newViewModel)
            {
                newViewModel.MessageAppended += TranscriptViewModel_MessageAppended;
                newViewModel.Cleared += TranscriptViewModel_Cleared;
                newViewModel.NavigatedToEntry += TranscriptViewModel_NavigatedToEntry;
            }
        }

        // True while the grid should follow new messages. It is decided only by scrolls the user
        // makes (the extent did not change), never by rows being appended, so a burst of appends
        // cannot make the grid lose the tail before layout catches up. Scrolling up clears it;
        // scrolling back to the bottom, or Ctrl+End, sets it again.
        private bool _following = true;

        private void TranscriptGrid_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (e.ExtentHeightChange != 0 || e.ViewportHeightChange != 0 || e.VerticalChange == 0)
            {
                return;
            }

            _following = e.VerticalOffset >= e.ExtentHeight - e.ViewportHeight - 1.0;
        }

        private void TranscriptViewModel_MessageAppended(object? sender, TranscriptEntry entry)
        {
            if (_following)
            {
                dgTranscript.ScrollIntoView(entry);
            }
        }

        private void TranscriptPanel_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (Keyboard.Modifiers != ModifierKeys.Control)
            {
                return;
            }

            if (e.Key == Key.End)
            {
                GoToBottom();
                e.Handled = true;
            }
            else if (e.Key == Key.Home)
            {
                GoToTop();
                e.Handled = true;
            }
        }

        private void GoToBottom()
        {
            _following = true;
            (DataContext as TranscriptViewModel)?.GoToBottomCommand.Execute(null);
            FocusGrid();
        }

        private void GoToTop()
        {
            _following = false;
            (DataContext as TranscriptViewModel)?.GoToTopCommand.Execute(null);
            FocusGrid();
        }

        private void FocusGrid()
        {
            if (!dgTranscript.IsKeyboardFocusWithin)
            {
                dgTranscript.Focus();
            }
        }

        private void mnuTranscriptGoToBottom_Click(object sender, RoutedEventArgs e) => GoToBottom();

        private void mnuTranscriptGoToTop_Click(object sender, RoutedEventArgs e) => GoToTop();

        private void TranscriptViewModel_Cleared(object? sender, System.EventArgs e)
        {
            // Entries.Clear() already updates the bound DataGrid via INotifyCollectionChanged -
            // nothing further to do here; subscription kept only for shape-parity with MessageAppended.
        }

        private void TranscriptViewModel_NavigatedToEntry(object? sender, TranscriptEntry entry)
        {
            dgTranscript.ScrollIntoView(entry);
        }

        private void TranscriptRow_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            _rightClickedEntry = (sender as FrameworkElement)?.DataContext as TranscriptEntry;
        }

        private void mnuTranscriptClear_Click(object sender, RoutedEventArgs e)
        {
            (DataContext as TranscriptViewModel)?.ClearTranscriptCommand.Execute(null);
        }

        private void mnuTranscriptSave_Click(object sender, RoutedEventArgs e)
        {
            (DataContext as TranscriptViewModel)?.SaveTranscriptCommand.Execute(null);
        }

        private void mnuTranscriptCopy_Click(object sender, RoutedEventArgs e)
        {
            (DataContext as TranscriptViewModel)?.CopyTranscriptCommand.Execute(null);
        }

        private void mnuTranscriptCopyRow_Click(object sender, RoutedEventArgs e)
        {
            (DataContext as TranscriptViewModel)?.CopyRowCommand.Execute(_rightClickedEntry);
        }

        private void mnuTranscriptNextError_Click(object sender, RoutedEventArgs e)
        {
            (DataContext as TranscriptViewModel)?.NextErrorCommand.Execute(null);
        }

        private void mnuTranscriptPreviousError_Click(object sender, RoutedEventArgs e)
        {
            (DataContext as TranscriptViewModel)?.PreviousErrorCommand.Execute(null);
        }
    }
}
