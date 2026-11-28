using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using MediaScout.Converters;

namespace MediaScout.Helpers
{
    /// <summary>
    /// Makes a gallery tile grow and shrink with the application font size setting (the main window's <c>AppFontSize</c>), so the
    /// tiles follow it the way the text does. Set it on the tile's outermost element.
    /// </summary>
    public static class TileScale
    {
        public static readonly DependencyProperty FollowsAppFontSizeProperty =
            DependencyProperty.RegisterAttached("FollowsAppFontSize", typeof(bool), typeof(TileScale), new PropertyMetadata(false, OnFollowsAppFontSizeChanged));

        private static readonly FontSizeToScaleFactorConverter Converter = new();

        public static bool GetFollowsAppFontSize(DependencyObject element) => (bool)element.GetValue(FollowsAppFontSizeProperty);

        public static void SetFollowsAppFontSize(DependencyObject element, bool value) => element.SetValue(FollowsAppFontSizeProperty, value);

        private static void OnFollowsAppFontSizeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not FrameworkElement tile)
            {
                return;
            }

            if ((bool)e.NewValue)
            {
                // The window the tile belongs to is only known once the tile is part of it.
                tile.Loaded += OnTileLoaded;
                if (tile.IsLoaded)
                {
                    Follow(tile);
                }
            }
            else
            {
                tile.Loaded -= OnTileLoaded;
                tile.ClearValue(FrameworkElement.LayoutTransformProperty);
            }
        }

        private static void OnTileLoaded(object sender, RoutedEventArgs e) => Follow((FrameworkElement)sender);

        private static void Follow(FrameworkElement tile)
        {
            if (Window.GetWindow(tile) is not { } window)
            {
                return;
            }

            Binding scale = new(nameof(MainWindow.AppFontSize)) { Source = window, Converter = Converter };
            ScaleTransform transform = new();
            BindingOperations.SetBinding(transform, ScaleTransform.ScaleXProperty, scale);
            BindingOperations.SetBinding(transform, ScaleTransform.ScaleYProperty, scale);
            tile.LayoutTransform = transform;
        }
    }
}
