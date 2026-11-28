using System;
using System.IO;
using System.Windows.Media.Imaging;

namespace MediaScout.Helpers
{
    public static class BitmapImageHelper
    {
        // Callers are expected to check File.Exists(filePath) first - "no file yet" is a valid,
        // non-exceptional case handled before this method is ever called. What this catches is a
        // real failure to read/decode a file that does exist: locked/in-use, permission denied, or
        // corrupt/unrecognized image data. Anything else (e.g. a bug in the caller) is allowed to
        // propagate rather than silently becoming "no image".
        //
        // decodePixelWidth of 0 means "full resolution". Anything larger asks WPF to decode a
        // scaled-down surface, which is what keeps a non-virtualizing gallery of poster tiles from
        // materializing tens of full-size bitmaps at once - see ImageLoader.
        public static BitmapImage? LoadFromFile(string filePath, int decodePixelWidth = 0)
        {
            try
            {
                return LoadFromBytes(File.ReadAllBytes(filePath), decodePixelWidth);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }

        public static BitmapImage? LoadFromBytes(byte[] imageBytes, int decodePixelWidth = 0)
        {
            try
            {
                BitmapImage bitmapImage = new();
                bitmapImage.BeginInit();

                // Ordering below is load-bearing, and all of it must precede EndInit():
                //  - CacheOption before StreamSource, so EndInit() pulls and decodes the stream now
                //    rather than retaining a lazy reference to it.
                //  - DecodePixelWidth before EndInit(), because EndInit() is where the decode
                //    happens; assigning it afterwards throws. That is why "decode small" can't be
                //    retrofitted onto an already-loaded BitmapImage and has to be decided here.
                // NOTE: deliberately not setting CreateOptions = IgnoreImageCache here. That flag
                // is meant for Uri-sourced bitmaps; combined with a StreamSource (as below) it hits
                // a WPF bug where BitmapImage.FinalizeCreation() throws ArgumentNullException from
                // ImagingCache.RemoveFromCache trying to key a Hashtable lookup on a null Uri. Since
                // this loader always decodes from bytes rather than a Uri, WPF's own bitmap cache
                // never enters the picture anyway - DecodedImageCache is the only cache in play.
                bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
                bitmapImage.StreamSource = new MemoryStream(imageBytes, writable: false);

                int clampedWidth = ClampToSourceWidth(imageBytes, decodePixelWidth);
                if (clampedWidth > 0)
                {
                    // Width ONLY - WPF derives the height and preserves aspect ratio. Setting
                    // DecodePixelHeight as well would non-uniformly squash 2:3 posters and 16:9
                    // backdrops toward whichever pair happened to be requested.
                    bitmapImage.DecodePixelWidth = clampedWidth;
                }

                bitmapImage.EndInit();

                // Freeze() strips the DispatcherObject affinity acquired by constructing this on a
                // pool thread. Without it the result is unusable from the UI thread, so a bitmap
                // that can't freeze is a failure rather than a latent InvalidOperationException.
                if (!bitmapImage.CanFreeze)
                {
                    return null;
                }

                bitmapImage.Freeze();
                return bitmapImage;
            }
            catch (Exception ex) when (ex is NotSupportedException or FileFormatException or ArgumentException or OverflowException)
            {
                return null;
            }
        }

        // DecodePixelWidth will happily UPSCALE: asking for 800 from a 185px TMDB thumb allocates an
        // 800px surface and produces a blurrier image than doing nothing at all. Reading the header
        // first costs microseconds - DelayCreation plus CacheOption.None decodes no pixels.
        private static int ClampToSourceWidth(byte[] imageBytes, int decodePixelWidth)
        {
            if (decodePixelWidth <= 0)
            {
                return 0;
            }

            try
            {
                using MemoryStream probeStream = new(imageBytes, writable: false);
                BitmapFrame frame = BitmapFrame.Create(probeStream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
                return frame.PixelWidth <= decodePixelWidth ? 0 : decodePixelWidth;
            }
            catch (Exception ex) when (ex is NotSupportedException or FileFormatException or ArgumentException or OverflowException)
            {
                // Let the real decode below produce the definitive failure.
                return decodePixelWidth;
            }
        }
    }
}
