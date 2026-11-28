using System;
using System.Globalization;
using System.IO;
using System.Windows.Data;

namespace MediaScout.Converters
{
    // Returns just the containing folder of a full file path (e.g. the Details grids' "Folder"
    // column, derived from MovieFile.FilePath/Episode.FilePath - both already the file's own full
    // path, with Name already just the raw file name, so only the folder half needs deriving).
    public class FilePathToFolderConverter : IValueConverter
    {
        public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value is string filePath && !String.IsNullOrEmpty(filePath)
                ? Path.GetDirectoryName(filePath)
                : null;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
