using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace MediaScout.Behaviors
{
    // Injects a Visual-Studio-Error-List-style "Show Columns" submenu (one checkable MenuItem per
    // DataGridColumn, toggling its Visibility) as the first item of the DataGrid's own ContextMenu.
    // View-only: no ViewModel involvement, so any DataGrid in the app can opt in with a single
    // attached property instead of hand-writing the imperative per-column Visibility wiring
    // TranscriptPanel.xaml.cs used to need just for its Time column (see git history). Persistence
    // (PersistenceKey below) is opt-in on top of that - a grid that only sets EnableColumnChooser
    // stays exactly session-only.
    public static class DataGridColumnChooserBehavior
    {
        public static readonly DependencyProperty EnableColumnChooserProperty =
            DependencyProperty.RegisterAttached(
                "EnableColumnChooser",
                typeof(bool),
                typeof(DataGridColumnChooserBehavior),
                new PropertyMetadata(false, OnEnableColumnChooserChanged));

        public static void SetEnableColumnChooser(DataGrid grid, bool value) => grid.SetValue(EnableColumnChooserProperty, value);
        public static bool GetEnableColumnChooser(DataGrid grid) => (bool)grid.GetValue(EnableColumnChooserProperty);

        // Overrides the submenu item's label for a column whose Header isn't human-readable on its
        // own (e.g. the Transcript grid's icon-only Severity column, Header=""). Also doubles as the
        // column's persistence identifier - see ColumnChooserHiddenColumns/ColumnWidths below.
        public static readonly DependencyProperty DisplayNameProperty =
            DependencyProperty.RegisterAttached(
                "DisplayName",
                typeof(string),
                typeof(DataGridColumnChooserBehavior),
                new PropertyMetadata(null));

        public static void SetDisplayName(DataGridColumn column, string? value) => column.SetValue(DisplayNameProperty, value);
        public static string? GetDisplayName(DataGridColumn column) => (string?)column.GetValue(DisplayNameProperty);

        // Opt-in: when set, this grid's hidden-column choices are restored on load and saved on every
        // toggle, via the single shared ColumnChooserHiddenColumns setting (one setting for every
        // grid that adopts this behavior, not one per grid - see SaveHiddenColumns). Left null, the
        // grid behaves exactly as before: session-only, nothing written to Settings.
        public static readonly DependencyProperty PersistenceKeyProperty =
            DependencyProperty.RegisterAttached(
                "PersistenceKey",
                typeof(string),
                typeof(DataGridColumnChooserBehavior),
                new PropertyMetadata(null));

        public static void SetPersistenceKey(DataGrid grid, string? value) => grid.SetValue(PersistenceKeyProperty, value);
        public static string? GetPersistenceKey(DataGrid grid) => (string?)grid.GetValue(PersistenceKeyProperty);

        // Opt-in (requires PersistenceKey too): adds a checkable "Lock Column Widths" item, matching
        // Visual Studio's own grids, that toggles DataGrid.CanUserResizeColumns for every column at
        // once. A column that already hardcodes CanUserResize="False" in XAML (e.g. the Transcript
        // grid's icon-only Severity/Type columns) stays locked either way - WPF only lets a column
        // resize when both the column and the grid allow it, so this lock item never needs to touch
        // those columns individually. The lock state and every resizable column's current pixel width
        // are both persisted (ColumnWidthLockedGrids/ColumnWidths below) so a session's layout survives
        // a restart; with nothing persisted yet, a column simply keeps its XAML-declared Width
        // ("Auto"/"SizeToCells"), which is the sensible first-run default.
        public static readonly DependencyProperty EnableColumnWidthLockProperty =
            DependencyProperty.RegisterAttached(
                "EnableColumnWidthLock",
                typeof(bool),
                typeof(DataGridColumnChooserBehavior),
                new PropertyMetadata(false));

        public static void SetEnableColumnWidthLock(DataGrid grid, bool value) => grid.SetValue(EnableColumnWidthLockProperty, value);
        public static bool GetEnableColumnWidthLock(DataGrid grid) => (bool)grid.GetValue(EnableColumnWidthLockProperty);

        private static void OnEnableColumnChooserChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not DataGrid grid || !(bool)e.NewValue)
            {
                return;
            }

            if (grid.IsLoaded)
            {
                BuildContextMenuExtras(grid);
            }
            else
            {
                grid.Loaded += OnGridLoaded;
            }
        }

        private static void OnGridLoaded(object sender, RoutedEventArgs e)
        {
            var grid = (DataGrid)sender;
            grid.Loaded -= OnGridLoaded;
            BuildContextMenuExtras(grid);
        }

        private static void BuildContextMenuExtras(DataGrid grid)
        {
            if (grid.ContextMenu is not ContextMenu contextMenu)
            {
                return;
            }

            string? persistenceKey = GetPersistenceKey(grid);
            if (persistenceKey != null)
            {
                ApplyPersistedVisibility(grid, persistenceKey);
            }

            var showColumnsItem = new MenuItem { Header = "Show Columns" };
            foreach (DataGridColumn column in grid.Columns)
            {
                string? displayName = GetDisplayName(column) ?? column.Header?.ToString();
                if (string.IsNullOrEmpty(displayName))
                {
                    continue;
                }

                var toggleItem = new MenuItem
                {
                    Header = displayName,
                    IsCheckable = true,
                    IsChecked = column.Visibility == Visibility.Visible,
                    // Keeps the menu open across a toggle, matching Visual Studio's Show Columns
                    // submenu, so several columns can be flipped in one right-click session.
                    StaysOpenOnClick = true,
                };
                toggleItem.Click += (_, _) =>
                {
                    column.Visibility = toggleItem.IsChecked ? Visibility.Visible : Visibility.Collapsed;
                    if (persistenceKey != null)
                    {
                        SaveHiddenColumns(grid, persistenceKey!);
                    }
                };
                showColumnsItem.Items.Add(toggleItem);
            }

            contextMenu.Items.Insert(0, new Separator());

            if (persistenceKey != null && GetEnableColumnWidthLock(grid))
            {
                ApplyPersistedWidths(grid, persistenceKey);
                AttachWidthChangeTracking(grid, persistenceKey);
                contextMenu.Items.Insert(0, BuildLockColumnWidthsMenuItem(grid, persistenceKey));
            }

            contextMenu.Items.Insert(0, showColumnsItem);
        }

        // ColumnChooserHiddenColumns holds one comma-separated "{PersistenceKey}:{ColumnIdentifier}"
        // token per hidden column, across every grid that opts into persistence - a single shared
        // setting rather than one per grid, so a future adopter needs no new Settings.settings entry.
        // A column with no entry is visible, so a column added in a later release defaults to shown.
        private static IEnumerable<(string Key, string Column)> ParseHiddenColumns() =>
            Properties.Settings.Default.ColumnChooserHiddenColumns
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(token => token.Split(':', 2))
                .Where(parts => parts.Length == 2)
                .Select(parts => (parts[0], parts[1]));

        private static void ApplyPersistedVisibility(DataGrid grid, string persistenceKey)
        {
            HashSet<string> hiddenForThisGrid = ParseHiddenColumns()
                .Where(entry => entry.Key == persistenceKey)
                .Select(entry => entry.Column)
                .ToHashSet();

            foreach (DataGridColumn column in grid.Columns)
            {
                string? id = GetDisplayName(column) ?? column.Header?.ToString();
                if (id != null && hiddenForThisGrid.Contains(id))
                {
                    column.Visibility = Visibility.Collapsed;
                }
            }
        }

        private static void SaveHiddenColumns(DataGrid grid, string persistenceKey)
        {
            IEnumerable<(string Key, string Column)> otherGrids = ParseHiddenColumns().Where(entry => entry.Key != persistenceKey);
            IEnumerable<(string Key, string Column)> thisGridHidden = grid.Columns
                .Where(column => column.Visibility != Visibility.Visible)
                .Select(column => GetDisplayName(column) ?? column.Header?.ToString())
                .Where(id => id != null)
                .Select(id => (Key: persistenceKey, Column: id!));

            Properties.Settings.Default.ColumnChooserHiddenColumns =
                string.Join(",", otherGrids.Concat(thisGridHidden).Select(entry => $"{entry.Key}:{entry.Column}"));
            Properties.Settings.Default.Save();
        }

        private static MenuItem BuildLockColumnWidthsMenuItem(DataGrid grid, string persistenceKey)
        {
            bool locked = IsWidthLockPersisted(persistenceKey);
            grid.CanUserResizeColumns = !locked;

            var lockItem = new MenuItem
            {
                Header = "Lock Column Widths",
                IsCheckable = true,
                IsChecked = locked,
            };
            lockItem.Click += (_, _) =>
            {
                grid.CanUserResizeColumns = !lockItem.IsChecked;
                SaveWidthLockState(persistenceKey, lockItem.IsChecked);
            };
            return lockItem;
        }

        private static bool IsWidthLockPersisted(string persistenceKey) =>
            Properties.Settings.Default.ColumnWidthLockedGrids
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Contains(persistenceKey);

        private static void SaveWidthLockState(string persistenceKey, bool locked)
        {
            HashSet<string> lockedGrids = Properties.Settings.Default.ColumnWidthLockedGrids
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .ToHashSet();

            if (locked)
            {
                lockedGrids.Add(persistenceKey);
            }
            else
            {
                lockedGrids.Remove(persistenceKey);
            }

            Properties.Settings.Default.ColumnWidthLockedGrids = string.Join(",", lockedGrids);
            Properties.Settings.Default.Save();
        }

        // ColumnWidths holds one comma-separated "{PersistenceKey}:{ColumnIdentifier}:{PixelWidth}"
        // token per column a user has ever resized, same shared-setting shape as
        // ColumnChooserHiddenColumns above. A column with no entry keeps its XAML-declared Width
        // ("Auto"/"SizeToCells") - the sensible default for a first-time user with nothing persisted
        // yet. Columns that hardcode CanUserResize="False" (the icon-only columns) are never included:
        // their width is fixed in XAML and isn't part of this feature.
        private static IEnumerable<(string Key, string Column, double Width)> ParseColumnWidths() =>
            Properties.Settings.Default.ColumnWidths
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(token => token.Split(':', 3))
                .Where(parts => parts.Length == 3 && double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                .Select(parts => (parts[0], parts[1], double.Parse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture)));

        private static void ApplyPersistedWidths(DataGrid grid, string persistenceKey)
        {
            Dictionary<string, double> widthsForThisGrid = ParseColumnWidths()
                .Where(entry => entry.Key == persistenceKey)
                .ToDictionary(entry => entry.Column, entry => entry.Width);

            foreach (DataGridColumn column in grid.Columns)
            {
                if (!column.CanUserResize)
                {
                    continue;
                }

                string? id = GetDisplayName(column) ?? column.Header?.ToString();
                if (id != null && widthsForThisGrid.TryGetValue(id, out double width))
                {
                    column.Width = new DataGridLength(width, DataGridLengthUnitType.Pixel);
                }
            }
        }

        // Watches every resizable column's Width for changes (there's no dedicated "resize completed"
        // event on DataGridColumn, so DependencyPropertyDescriptor is the only way to observe it) and
        // saves after a short quiet period rather than on every intermediate value during a drag, to
        // avoid hammering Settings.Default.Save()'s disk write on each pixel of mouse movement.
        private static void AttachWidthChangeTracking(DataGrid grid, string persistenceKey)
        {
            var saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            saveTimer.Tick += (_, _) =>
            {
                saveTimer.Stop();
                SaveColumnWidths(grid, persistenceKey);
            };

            DependencyPropertyDescriptor widthDescriptor =
                DependencyPropertyDescriptor.FromProperty(DataGridColumn.WidthProperty, typeof(DataGridColumn));

            foreach (DataGridColumn column in grid.Columns)
            {
                if (!column.CanUserResize)
                {
                    continue;
                }

                widthDescriptor.AddValueChanged(column, (_, _) =>
                {
                    saveTimer.Stop();
                    saveTimer.Start();
                });
            }
        }

        private static void SaveColumnWidths(DataGrid grid, string persistenceKey)
        {
            IEnumerable<(string Key, string Column, double Width)> otherGrids =
                ParseColumnWidths().Where(entry => entry.Key != persistenceKey);
            IEnumerable<(string Key, string Column, double Width)> thisGridWidths = grid.Columns
                .Where(column => column.CanUserResize && column.Width.IsAbsolute)
                .Select(column => (Column: GetDisplayName(column) ?? column.Header?.ToString(), Width: column.Width.DisplayValue))
                .Where(entry => entry.Column != null)
                .Select(entry => (Key: persistenceKey, Column: entry.Column!, entry.Width));

            Properties.Settings.Default.ColumnWidths = string.Join(",",
                otherGrids.Concat(thisGridWidths)
                    .Select(entry => $"{entry.Key}:{entry.Column}:{entry.Width.ToString(CultureInfo.InvariantCulture)}"));
            Properties.Settings.Default.Save();
        }
    }
}
