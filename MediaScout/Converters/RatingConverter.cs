using System;
using System.Globalization;
using System.Windows.Data;

namespace MediaScout.Converters
{
    public class RatingConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo cultureInfo)
        {
            return ((Decimal)value / 2);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            Decimal decimalValue = (Decimal)((Double)value * 2);
            return decimalValue;
        }
    }
}
