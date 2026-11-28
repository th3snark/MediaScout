using System;
using System.Globalization;
using System.Linq;
using System.Windows.Data;

namespace MediaScout.Converters
{
    // ANDs every bound boolean together - used to gate the Detail panels' Save buttons on both the
    // item's own MetadataChanged flag and the ViewModel's CanEditMetadata flag (whether any save
    // format is currently enabled), without routing Save through the command's CanExecute.
    public class BooleanAndConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            return values.All(value => value is bool booleanValue && booleanValue);
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
