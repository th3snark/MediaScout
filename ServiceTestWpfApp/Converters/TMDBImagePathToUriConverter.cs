using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace ServiceTestWpfApp.Converters
{
    public class TMDBImagePathToUriConverter : IValueConverter
    {
        private const string NullImage = "pack://application:,,,/ServiceTestWpfApp;component/Images/NullImage.jpg";
        private static readonly Uri NullImageUri = new(NullImage, UriKind.RelativeOrAbsolute);

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            switch (value)
            {
                case String imagePath when !String.IsNullOrWhiteSpace(imagePath):
                    // TMDB paths are always host-relative, but guard against a future/unexpected
                    // fully-qualified URL so we don't double-prefix it into something invalid.
                    if (imagePath.Contains("://"))
                    {
                        return new Uri(imagePath, UriKind.Absolute);
                    }

                    string prefix = (string)parameter;
                    if (String.IsNullOrEmpty(prefix))
                    {
                        return NullImageUri;
                    }

                    return new Uri($"{prefix}{imagePath}", UriKind.Absolute);

                case Uri uri:
                    return new BitmapImage(uri);

                default:
                    return NullImageUri;
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
