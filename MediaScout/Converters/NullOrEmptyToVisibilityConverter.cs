using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace MediaScout.Converters
{
    // Used by MovieFilePanel's and TVShowEpisodesPanel's technical-info chip rows: collapses a chip
    // (or the whole row) when its bound value is null (not yet probed, or e.g. no audio stream),
    // instead of showing an empty bordered box.
    public class NullOrEmptyToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return String.IsNullOrEmpty(value as string) ? Visibility.Collapsed : Visibility.Visible;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
