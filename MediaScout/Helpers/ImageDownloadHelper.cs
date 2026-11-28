using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Messages;

namespace MediaScout.Helpers
{
    public class ImageDownloadHelper
    {
        private readonly HttpClient _client;
        private readonly IMessenger _messenger;

        // Posters/backdrops/banners/actor thumbs are all saved to two independent on-disk locations
        // when both XBMC and My Movies metadata are enabled (MovieScout/TVScout each call this
        // method once per destination with the same sourceUri) - remembering where a given URI was
        // already saved lets a second destination be filled by a local copy instead of fetching the
        // same remote bytes over HTTP again. ImageDownloadHelper is injected once into the singleton
        // TVScoutFactory/MovieScoutFactory (see SingleInstanceManager's AddSingleton registrations),
        // so this cache lives for the whole app session - a welcome side effect is that reprocessing
        // the same show/movie again later in the same session also skips re-downloading unchanged
        // images, not just the XBMC/My Movies pair. Bounded by distinct image URLs ever fetched this
        // session, which stays small enough to be a non-issue for a desktop app.
        private readonly Dictionary<string, string> _downloadedFileByUri = [with(StringComparer.OrdinalIgnoreCase)];

        public ImageDownloadHelper(HttpClient client, IMessenger messenger)
        {
            _client = client;
            _messenger = messenger;
        }

        public async Task DownloadToFileAsync(string sourceUri, string targetFile, CancellationToken cancellationToken = default)
        {
            try
            {
                if (_downloadedFileByUri.TryGetValue(sourceUri, out string? existingFile)
                    && File.Exists(existingFile)
                    && !string.Equals(existingFile, targetFile, StringComparison.OrdinalIgnoreCase))
                {
                    File.Copy(existingFile, targetFile, overwrite: true);
                }
                else
                {
                    byte[] bytes = await RemoteImageFetcher.GetBytesAsync(_client, sourceUri, cancellationToken);

                    using (MemoryStream memoryStream = new(bytes))
                    using (Image image = Image.FromStream(memoryStream))
                    using (Bitmap bitmap = new(image))
                    {
                        bitmap.Save(targetFile, ImageFormat.Jpeg);
                    }

                    _downloadedFileByUri[sourceUri] = targetFile;
                }
            }
            catch (OperationCanceledException)
            {
                // An Abort or Skip the user asked for. Rethrown as-is (not wrapped like a real
                // failure below) so the operations engine can recognise and report it as a
                // cancellation; nothing is written to targetFile until a download has completed,
                // so there is no partial file to clean up.
                throw;
            }
            catch (Exception ex)
            {
                if (File.Exists(targetFile))
                {
                    File.Delete(targetFile);
                }
                throw new Exception(ex.Message, ex);
            }

            // The single choke point for "this file's bytes on disk just changed" - every download
            // in the app goes through this method, so no scan/picker/ViewModel call site needs its
            // own invalidation logic. See ImageFileChangedMessage.
            _messenger.Send(new ImageFileChangedMessage(targetFile));
        }
    }
}
