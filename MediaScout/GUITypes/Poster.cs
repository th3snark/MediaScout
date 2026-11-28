using System;
using System.IO;
using System.Windows.Media.Imaging;

namespace MediaScout.GUITypes
{
    public class Poster
    {
        private string? _posterUri;
        private string? _thumbUri;
        private string? _fileName;
        private string? _resolution;

        public string? PosterUri
        {
            get { return _posterUri; }
            set
            {
                _posterUri = value;
                _fileName = Path.GetFileName(_posterUri);
            }
        }

        // A local file path, not a decoded image - ImageUserControl.SourcePath loads and decodes it
        // asynchronously (see ChangeImageDialog's dtPosters/dtBackdrops, which bind this same
        // property for both this class and PosterXML, whose ThumbUri is a remote URL string).
        public string? ThumbUri
        {
            get { return _thumbUri; }
            set { _thumbUri = value; }
        }

        public string? FileName
        {
            get { return _fileName; }
            set { _fileName = value; }
        }

        public string? Resolution
        {
            get { return _resolution; }
            set { _resolution = value; }
        }

        public Poster(string filePath)
        {
            if (File.Exists(filePath))
            {
                PosterUri = filePath;
                ThumbUri = filePath;
                Resolution = ReadResolution(filePath);
            }
        }

        // Header-only read: reports pixel dimensions without decoding the full image, which used
        // to happen here on the UI thread for every local poster file in the folder just to render
        // this label. The actual thumbnail decode now happens off-thread, on demand, in ImageLoader.
        private static string ReadResolution(string filePath)
        {
            try
            {
                using FileStream stream = File.OpenRead(filePath);
                BitmapFrame frame = BitmapFrame.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
                return String.Format("{0}x{1}", frame.PixelWidth, frame.PixelHeight);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or FileFormatException)
            {
                return "Unknown Resolution";
            }
        }
    }
}
