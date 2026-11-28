using System;
using System.Globalization;
using System.Windows.Data;
using MediaScout.Helpers;

namespace MediaScout.Converters
{
    // Joins a search result's title and year as "Title (Year)" for the result lists, without doubling a year the title already
    // carries (TVDB names a series "The Bridge (2011)" to tell it from another "The Bridge"). Display only: the name is not changed.
    public class TitleWithYearConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
            Join(values.Length > 0 ? values[0] as string : null, values.Length > 1 ? values[1] as string : null);

        public static string Join(string? title, string? year)
        {
            title = title?.Trim() ?? string.Empty;
            return title.Length == 0 || string.IsNullOrWhiteSpace(year) || SearchTitleMatch.HasTrailingYear(title) ? title : $"{title} ({year.Trim()})";
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}
