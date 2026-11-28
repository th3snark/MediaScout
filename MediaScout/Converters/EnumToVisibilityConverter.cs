using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace MediaScout.Converters
{
    // Returns Visible when the bound enum value's name matches the ConverterParameter string,
    // otherwise Hidden (not Collapsed - preserves the layout space the toggled panels relied on
    // when this was driven by direct Visibility assignment).
    public class EnumToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value == null || parameter == null)
            {
                return Visibility.Hidden;
            }

            return String.Equals(value.ToString(), parameter.ToString(), StringComparison.Ordinal)
                ? Visibility.Visible
                : Visibility.Hidden;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
