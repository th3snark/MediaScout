using System;
using System.IO;
using System.Threading.Tasks;
using FFMpegCore;

namespace MediaScout.Helpers
{
    public static class VideoFileHelper
    {
        // FFMpegCore's Snapshot validates the output extension against its own known
        // image extensions, which rejects the XBMC ".tbn" extension even though a .tbn file is just
        // a JPEG under a different name - so this always snapshots to a real .jpg first, then copies
        // it to the caller's actual target path (whatever extension that is).
        public static async Task<bool> SaveThumbAsync(string videoFilename, string thumbFilename, double positionPercent)
        {
            await FFmpegProvisioningHelper.EnsureFFmpegAvailableAsync();

            IMediaAnalysis mediaInfo = await FFProbe.AnalyseAsync(videoFilename);
            if (mediaInfo.PrimaryVideoStream == null)
            {
                return false;
            }

            TimeSpan captureTime = TimeSpan.FromSeconds(mediaInfo.Duration.TotalSeconds * positionPercent);

            string tempJpg = Path.GetTempFileName() + ".jpg";
            try
            {
                FFMpegResult result = await FFMpeg.Snapshot(videoFilename, tempJpg, captureTime: captureTime).ProcessAsynchronously();
                if (!result.Success)
                {
                    return false;
                }

                File.Copy(tempJpg, thumbFilename, overwrite: true);
                return true;
            }
            finally
            {
                if (File.Exists(tempJpg))
                {
                    File.Delete(tempJpg);
                }
            }
        }
    }
}
