using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace MediaScout.Controls
{
    /// <summary>When a <see cref="SearchTextBox"/> raises its Search event.</summary>
    public enum SearchMode
    {
        /// <summary>Shortly after the text stops changing. The button clears the text and Escape clears it too.</summary>
        Instant,

        /// <summary>When Enter is pressed in the box or the button is pressed.</summary>
        Delayed,
    }

    /// <summary>
    /// A text box with a hint shown while it is empty and a button on its right: a magnifier that searches (Delayed mode) or a
    /// cross that clears the text (Instant mode). Raises <see cref="Search"/> according to its <see cref="SearchMode"/>.
    /// </summary>
    public class SearchTextBox : TextBox
    {
        // How long the text must sit still before an Instant search runs, so typing does not search on every key.
        private static readonly TimeSpan InstantSearchDelay = TimeSpan.FromMilliseconds(500);

        public static readonly DependencyProperty LabelTextProperty =
            DependencyProperty.Register(nameof(LabelText), typeof(string), typeof(SearchTextBox));

        public static readonly DependencyProperty LabelTextColorProperty =
            DependencyProperty.Register(nameof(LabelTextColor), typeof(Brush), typeof(SearchTextBox));

        public static readonly DependencyProperty SearchModeProperty =
            DependencyProperty.Register(nameof(SearchMode), typeof(SearchMode), typeof(SearchTextBox), new PropertyMetadata(SearchMode.Instant));

        private static readonly DependencyPropertyKey HasTextPropertyKey =
            DependencyProperty.RegisterReadOnly(nameof(HasText), typeof(bool), typeof(SearchTextBox), new PropertyMetadata(false));

        public static readonly DependencyProperty HasTextProperty = HasTextPropertyKey.DependencyProperty;

        public static readonly RoutedEvent SearchEvent =
            EventManager.RegisterRoutedEvent(nameof(Search), RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(SearchTextBox));

        static SearchTextBox()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(SearchTextBox), new FrameworkPropertyMetadata(typeof(SearchTextBox)));
        }

        private readonly DispatcherTimer _instantSearchTimer;
        private Button? _searchButton;

        public SearchTextBox()
        {
            _instantSearchTimer = new DispatcherTimer { Interval = InstantSearchDelay };
            _instantSearchTimer.Tick += (_, _) =>
            {
                _instantSearchTimer.Stop();
                RaiseSearch();
            };
        }

        /// <summary>The hint shown while the box is empty.</summary>
        public string LabelText
        {
            get => (string)GetValue(LabelTextProperty);
            set => SetValue(LabelTextProperty, value);
        }

        public Brush LabelTextColor
        {
            get => (Brush)GetValue(LabelTextColorProperty);
            set => SetValue(LabelTextColorProperty, value);
        }

        public SearchMode SearchMode
        {
            get => (SearchMode)GetValue(SearchModeProperty);
            set => SetValue(SearchModeProperty, value);
        }

        public bool HasText
        {
            get => (bool)GetValue(HasTextProperty);
            private set => SetValue(HasTextPropertyKey, value);
        }

        public event RoutedEventHandler Search
        {
            add => AddHandler(SearchEvent, value);
            remove => RemoveHandler(SearchEvent, value);
        }

        public override void OnApplyTemplate()
        {
            if (_searchButton != null)
            {
                _searchButton.Click -= OnSearchButtonClick;
            }

            base.OnApplyTemplate();

            _searchButton = GetTemplateChild("PART_SearchButton") as Button;
            if (_searchButton != null)
            {
                _searchButton.Click += OnSearchButtonClick;
            }
        }

        protected override void OnTextChanged(TextChangedEventArgs e)
        {
            base.OnTextChanged(e);
            HasText = Text.Length > 0;

            if (SearchMode == SearchMode.Instant)
            {
                // Restart the wait: the search runs once typing pauses.
                _instantSearchTimer.Stop();
                _instantSearchTimer.Start();
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Key == Key.Escape && SearchMode == SearchMode.Instant)
            {
                Clear();
            }
            else if (e.Key is Key.Return or Key.Enter && SearchMode == SearchMode.Delayed)
            {
                RaiseSearch();
            }
            else
            {
                base.OnKeyDown(e);
            }
        }

        private void OnSearchButtonClick(object sender, RoutedEventArgs e)
        {
            if (!HasText)
            {
                return;
            }

            if (SearchMode == SearchMode.Instant)
            {
                Clear();
            }
            else
            {
                RaiseSearch();
            }
        }

        private void RaiseSearch() => RaiseEvent(new RoutedEventArgs(SearchEvent));
    }
}
