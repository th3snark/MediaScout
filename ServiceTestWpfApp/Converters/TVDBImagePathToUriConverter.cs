using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace ServiceTestWpfApp.Converters
{
    public class TVDBImagePathToUriConverter : IValueConverter
    {
        private const string NullImage = "pack://application:,,,/ServiceTestWpfApp;component/Images/NullImage.jpg";
        private static readonly Uri NullImageUri = new(NullImage, UriKind.RelativeOrAbsolute);

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            switch (value)
            {
                case String imagePath when !String.IsNullOrWhiteSpace(imagePath) && imagePath.ToLower() != "/banners/images/missing/series.jpg":
                    // TVDB endpoints are inconsistent about this: some return a fully-qualified
                    // URL, others (e.g. the localized/paged episodes endpoint) return a host-relative
                    // path. Only prepend the prefix when it's actually needed.
                    if (imagePath.Contains("://"))
                    {
                        return new Uri(imagePath, UriKind.Absolute);
                    }

                    string prefix = (string)parameter;
                    if (String.IsNullOrEmpty(prefix))
                    {
                        // A relative path with no prefix to resolve it against can't be turned
                        // into something WPF can load - fall back to the placeholder instead of
                        // a broken image icon.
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
