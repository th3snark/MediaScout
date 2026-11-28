using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FFMpegCore;
using MediaScout.Models.XML;

namespace MediaScout.Helpers
{
    // Generic (no Movie/TV-specific references) - shared unchanged by both MovieScout and TVScout,
    // which each apply their own media-type-specific probing/caching policy around it.
    public static class VideoTechInfoHelper
    {
        // Probes a video file's actual stream headers via ffprobe (FFMpegCore) - the same
        // provisioning/analysis pattern VideoFileHelper.SaveThumbAsync already uses for thumbnail
        // extraction. AspectRatio is computed from Width/Height rather than trusting ffprobe's own
        // DisplayAspectRatio tuple, to match the human "2.40:1" convention Kodi's OSD shows.
        public static async Task<StreamDetailsXML> ProbeAsync(string videoFilePath)
        {
            await FFmpegProvisioningHelper.EnsureFFmpegAvailableAsync();

            IMediaAnalysis mediaInfo = await FFProbe.AnalyseAsync(videoFilePath);

            StreamDetailsXML details = new()
            {
                SourceFileSizeBytes = new FileInfo(videoFilePath).Length,
                DurationSeconds = mediaInfo.Duration.TotalSeconds
            };

            if (mediaInfo.PrimaryVideoStream != null)
            {
                details.VideoCodec = mediaInfo.PrimaryVideoStream.CodecName;
                details.Width = mediaInfo.PrimaryVideoStream.Width ?? 0;
                details.Height = mediaInfo.PrimaryVideoStream.Height ?? 0;
                // RealFrameRate is what FFMpegCore 5.x exposed as FrameRate (ffprobe's r_frame_rate), kept so
                // the stored value doesn't change; AverageFrameRate would differ for variable-frame-rate video.
                details.FrameRate = mediaInfo.PrimaryVideoStream.RealFrameRate;
                details.AspectRatio = details.Height > 0
                    ? Math.Round(details.Width / (double)details.Height, 2)
                    : 0;
            }

            if (mediaInfo.PrimaryAudioStream != null)
            {
                details.AudioCodec = mediaInfo.PrimaryAudioStream.CodecName;
                details.AudioChannels = mediaInfo.PrimaryAudioStream.Channels ?? 0;
                details.AudioLanguage = mediaInfo.PrimaryAudioStream.Language;
            }

            if (mediaInfo.SubtitleStreams.Count > 0)
            {
                details.Subtitles = mediaInfo.SubtitleStreams.Select(s => new SubtitleTrackXML
                {
                    Codec = s.CodecName,
                    Language = s.Language,
                    Forced = s.Disposition?.TryGetValue("forced", out bool forced) == true && forced
                }).ToList();
            }

            return details;
        }

        // Skips re-probing (and thus the ffprobe process cost) when the cached value's recorded file
        // size still matches the file's current size - a rename/move doesn't change size, so this
        // survives those automatically, but a genuine content replacement (different size) is
        // detected and triggers a fresh probe. See the plan's "File association across renames and
        // moves" note for the full reasoning.
        public static async Task<StreamDetailsXML> ResolveAsync(string videoFilePath, StreamDetailsXML? cached, bool forceUpdate)
        {
            long currentSize = new FileInfo(videoFilePath).Length;
            if (!forceUpdate && cached != null && cached.SourceFileSizeBytes == currentSize)
            {
                return cached;
            }

            return await ProbeAsync(videoFilePath);
        }
    }
}
