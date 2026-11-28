using System;
using System.Globalization;
using System.Windows.Data;

namespace MediaScout.Converters
{
    // Derives a ScaleTransform ratio from the single AppFontSize setting for templates that scale
    // an image+text tile as one visual unit (poster tiles, Cast/Crew rows) - there's no such thing
    // as "font-sizing" a bitmap, so those keep a scale transform instead of a literal FontSize.
    public class FontSizeToScaleFactorConverter : IValueConverter
    {
        private const double BaselineFontSize = 14;

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return (double)value / BaselineFontSize;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
