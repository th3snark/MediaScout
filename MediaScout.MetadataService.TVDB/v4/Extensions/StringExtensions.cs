using System;
using System.Globalization;

namespace MediaScout.MetadataService.TVDB.v4.Extensions
{
    public static class StringExtensions
    {
        public static DateTime? ToNullableDateTime(this string? text)
        {
            if (DateTime.TryParseExact(text, "yyyy-M-d", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime result1))
            {
                return result1;
            }

            if (DateTime.TryParseExact(text, "yyyy-M-d HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime result2))
            {
                return result2;
            }

            if (DateTime.TryParseExact(text, "yy-M-d", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime result3))
            {
                return result3;
            }

            if (DateTime.TryParseExact(text, "yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime result4))
            {
                return result4;
            }

            return null;
        }
    }
}
