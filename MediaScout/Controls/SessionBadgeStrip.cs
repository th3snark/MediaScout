using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using MediaScout.Services;

namespace MediaScout.Controls
{
    /// <summary>
    /// The small row of glyphs after a movie / TV show in the list showing what has been done to it this session. It reads the
    /// shared <see cref="SessionActivityStore"/> by the item's folder path (the list items themselves are rebuilt on every
    /// reload, so they cannot carry the state) and redraws when the store says that folder changed. Collapsed while the
    /// feature is off or nothing has been done.
    /// </summary>
    public sealed class SessionBadgeStrip : StackPanel
    {
        public static readonly DependencyProperty FolderPathProperty = DependencyProperty.Register(
            nameof(FolderPath), typeof(string), typeof(SessionBadgeStrip),
            new PropertyMetadata(null, (d, _) => ((SessionBadgeStrip)d).Refresh()));

        private static readonly (SessionActivity Kind, string Glyph, string Label, string BrushKey)[] Badges =
        [
            (SessionActivity.Processed, "", "Processed", "AppSessionBadgeProcessedBrush"),
            (SessionActivity.Fetched, "", "Metadata fetched", "AppSessionBadgeFetchedBrush"),
            (SessionActivity.Stripped, "", "Stripped", "AppSessionBadgeStrippedBrush"),
            (SessionActivity.Artwork, "", "Artwork changed", "AppSessionBadgeArtworkBrush"),
            (SessionActivity.Subtitles, "", "Subtitles changed", "AppSessionBadgeSubtitlesBrush"),
        ];

        private readonly SessionActivityStore _store = SessionActivityStore.Current;

        public SessionBadgeStrip()
        {
            Orientation = Orientation.Horizontal;
            VerticalAlignment = VerticalAlignment.Center;
            Margin = new Thickness(0, 0, 4, 0);
            Visibility = Visibility.Collapsed;
            AutomationProperties.SetAutomationId(this, "SessionBadges");

            Loaded += (_, _) =>
            {
                _store.Changed += OnStoreChanged;
                Refresh();
            };
            Unloaded += (_, _) => _store.Changed -= OnStoreChanged;
        }

        // A bare panel has no automation peer, so the badges would be invisible to screen readers and UI tests.
        protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() =>
            new System.Windows.Automation.Peers.FrameworkElementAutomationPeer(this);

        public string? FolderPath
        {
            get => (string?)GetValue(FolderPathProperty);
            set => SetValue(FolderPathProperty, value);
        }

        private void OnStoreChanged(string? changedPath)
        {
            string? mine = FolderPath;
            if (changedPath is null || (mine is not null && string.Equals(SessionActivityStore.Normalise(mine), changedPath, StringComparison.OrdinalIgnoreCase)))
            {
                // The store raises this from whichever thread recorded the work.
                Dispatcher.BeginInvoke(Refresh);
            }
        }

        private void Refresh()
        {
            Children.Clear();

            IReadOnlyDictionary<SessionActivity, DateTime> done = _store.Enabled ? _store.Get(FolderPath) : new Dictionary<SessionActivity, DateTime>();
            if (done.Count == 0)
            {
                Visibility = Visibility.Collapsed;
                ToolTip = null;
                AutomationProperties.SetName(this, string.Empty);
                return;
            }

            Style? badgeStyle = TryFindResource("AppSessionBadgeStyle") as Style;
            Style? glyphStyle = TryFindResource("AppSessionBadgeIconStyle") as Style;
            List<string> lines = [];

            foreach ((SessionActivity kind, string glyph, string label, string brushKey) in Badges)
            {
                if (!done.TryGetValue(kind, out DateTime when))
                {
                    continue;
                }

                TextBlock icon = new() { Text = glyph };
                if (glyphStyle != null)
                {
                    icon.Style = glyphStyle;
                }

                Border badge = new() { Child = icon };
                if (badgeStyle != null)
                {
                    badge.Style = badgeStyle;
                }

                if (TryFindResource(brushKey) is Brush brush)
                {
                    badge.Background = brush;
                }

                Children.Add(badge);
                lines.Add($"{label} at {when:HH:mm}");
            }

            string text = string.Join(Environment.NewLine, lines);
            ToolTip = text;
            AutomationProperties.SetName(this, string.Join(", ", lines));
            Visibility = Visibility.Visible;
        }
    }
}
