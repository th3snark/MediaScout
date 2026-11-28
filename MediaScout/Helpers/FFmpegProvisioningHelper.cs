using System;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using FFMpegCore;

namespace MediaScout.Helpers
{
    // "Change Poster/Backdrop From File" needs ffmpeg/ffprobe, which FFMpegCore itself doesn't bundle. Rather
    // than require a manual prerequisite install, this downloads a static LGPL Windows build from
    // BtbN/FFmpeg-Builds' continuously-updated "latest" GitHub release on first use and caches it
    // under %APPDATA%\MediaScout\Tools\ffmpeg, alongside the existing Cache/Settings folders there.
    // The LGPL (not GPL) variant is used deliberately so redistributing the unmodified binary stays
    // license-clean without requiring MediaScout's own source to be disclosed.
    //
    // The download is a program that MediaScout later runs, so it is pinned to one dated release (BtbN keeps the
    // end-of-month autobuilds long term) and the zip must match a known SHA-256 before anything is extracted. To move
    // to a newer build, change all three constants together: the tag, the zip's name in that release, and the
    // digest GitHub shows for that asset (`gh api repos/BtbN/FFmpeg-Builds/releases/tags/<tag> --jq '.assets[] | {name, digest}'`).
    public static class FFmpegProvisioningHelper
    {
        private const string ReleaseTag = "autobuild-2026-10-31-12-59";
        private const string AssetName = "ffmpeg-N-128227-g4811625b5f-win64-lgpl.zip";
        public const string ExpectedSha256 = "6550f7abc950128fbb0069b4552f2972baccf5fbd819f2fd0abbe4ceb8d48734";

        private const string DownloadUrl = "https://github.com/BtbN/FFmpeg-Builds/releases/download/" + ReleaseTag + "/" + AssetName;

        private static readonly string ToolsBinDirectory = Path.Combine(UserDataLocations.ToolsFolder, "ffmpeg", "bin");

        private static readonly SemaphoreSlim ProvisioningLock = new(1, 1);
        private static bool _configured;

        public static async Task EnsureFFmpegAvailableAsync()
        {
            if (_configured)
            {
                return;
            }

            await ProvisioningLock.WaitAsync();
            try
            {
                if (_configured)
                {
                    return;
                }

                if (!IsProvisioned())
                {
                    await DownloadAndExtractAsync();
                }

                GlobalFFOptions.Configure(new FFOptions { BinaryFolder = ToolsBinDirectory });
                _configured = true;
            }
            finally
            {
                ProvisioningLock.Release();
            }
        }

        public static bool IsProvisioned()
        {
            return File.Exists(Path.Combine(ToolsBinDirectory, "ffmpeg.exe"))
                && File.Exists(Path.Combine(ToolsBinDirectory, "ffprobe.exe"));
        }

        /// <summary>Throws <see cref="InvalidDataException"/> unless the file's SHA-256 equals <paramref name="expectedHex"/> (any case).</summary>
        public static void VerifySha256(string path, string expectedHex)
        {
            string actual;
            using (FileStream stream = File.OpenRead(path))
            {
                actual = Convert.ToHexString(SHA256.HashData(stream));
            }

            if (!string.Equals(actual, expectedHex, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("The downloaded ffmpeg package did not match its expected checksum, so it was not installed.");
            }
        }

        private static async Task DownloadAndExtractAsync()
        {
            string tempZip = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.zip");
            string tempExtractDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());

            try
            {
                using (HttpClient client = new())
                using (Stream downloadStream = await client.GetStreamAsync(DownloadUrl))
                using (FileStream fileStream = File.Create(tempZip))
                {
                    await downloadStream.CopyToAsync(fileStream);
                }

                VerifySha256(tempZip, ExpectedSha256);

                ZipFile.ExtractToDirectory(tempZip, tempExtractDirectory);

                string extractedFFmpeg = Directory.GetFiles(tempExtractDirectory, "ffmpeg.exe", SearchOption.AllDirectories)[0];
                string extractedFFprobe = Directory.GetFiles(tempExtractDirectory, "ffprobe.exe", SearchOption.AllDirectories)[0];

                Directory.CreateDirectory(ToolsBinDirectory);
                File.Copy(extractedFFmpeg, Path.Combine(ToolsBinDirectory, "ffmpeg.exe"), overwrite: true);
                File.Copy(extractedFFprobe, Path.Combine(ToolsBinDirectory, "ffprobe.exe"), overwrite: true);
            }
            finally
            {
                if (File.Exists(tempZip))
                {
                    File.Delete(tempZip);
                }

                if (Directory.Exists(tempExtractDirectory))
                {
                    Directory.Delete(tempExtractDirectory, recursive: true);
                }
            }
        }
    }
}
