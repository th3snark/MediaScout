using System;
using System.Globalization;
using System.Windows.Data;

namespace MediaScout.Converters
{
    // Returns true when the bound enum value's name matches the ConverterParameter string,
    // otherwise false - lets a RadioButton's IsChecked reflect a bound enum value.
    // ConvertBack maps a checked RadioButton back to the enum value named by ConverterParameter
    // (RadioButton only ever raises IsChecked=True through this binding - unchecking one RadioButton
    // just means another in the same GroupName becomes checked instead - so an unchecked/false value
    // here is a no-op, not a "clear the enum" signal).
    public class EnumToBooleanConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value == null || parameter == null)
            {
                return false;
            }

            return String.Equals(value.ToString(), parameter.ToString(), StringComparison.Ordinal);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (parameter == null || value is not bool isChecked || !isChecked)
            {
                return Binding.DoNothing;
            }

            return Enum.Parse(targetType, parameter.ToString()!);
        }
    }
}
