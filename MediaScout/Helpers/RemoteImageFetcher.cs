using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace MediaScout.Helpers
{
    /// <summary>
    /// Downloads image bytes named by a metadata service. The address must be http or https, and the body is
    /// capped, so a bad or hostile response cannot make the app read a local path or hold gigabytes in memory
    /// before the image decoder ever sees it. Failures are <see cref="HttpRequestException"/>, which the callers
    /// already treat as "this artwork is unavailable".
    /// </summary>
    public static class RemoteImageFetcher
    {
        /// <summary>Far above any real poster, backdrop or banner (a few megabytes at most).</summary>
        public const long DefaultMaxBytes = 50L * 1024 * 1024;

        public static async Task<byte[]> GetBytesAsync(HttpClient client, string url, CancellationToken cancellationToken, long maxBytes = DefaultMaxBytes)
        {
            if (!WebLinkHelper.IsWebUrl(url))
            {
                throw new HttpRequestException("Image address is not an http or https URL: " + url);
            }

            using HttpResponseMessage response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            if (response.Content.Headers.ContentLength > maxBytes)
            {
                throw new HttpRequestException(String.Format("Image is larger than the {0} MB limit.", maxBytes / (1024 * 1024)));
            }

            using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using MemoryStream buffer = new();
            byte[] chunk = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
            {
                if (buffer.Length + read > maxBytes)
                {
                    throw new HttpRequestException(String.Format("Image is larger than the {0} MB limit.", maxBytes / (1024 * 1024)));
                }

                buffer.Write(chunk, 0, read);
            }

            return buffer.ToArray();
        }
    }
}
