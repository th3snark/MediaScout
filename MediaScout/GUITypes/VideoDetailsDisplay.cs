using System.Globalization;
using System.Linq;
using MediaScout.Helpers;
using MediaScout.Models.NFO;
using MediaScout.Models.XML;

namespace MediaScout.GUITypes
{
    /// <summary>
    /// What the panels show about a video: resolution, codecs, duration, file size and the subtitle chips. The values are
    /// derived from the video file itself (see VideoTechInfoHelper), read from whichever of the XML or NFO metadata was
    /// loaded, so they are not editable and changing them never marks the metadata as changed. Shared by movies and
    /// episodes, which show the same things; the panels bind to these properties on the movie or episode itself.
    /// </summary>
    public abstract class VideoDetailsDisplay : MetadataItem
    {
        public string? Resolution
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(Resolution));
            }
        }

        public string? VideoCodec
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(VideoCodec));
            }
        }

        public string? AspectRatio
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(AspectRatio));
            }
        }

        public string? AudioCodec
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(AudioCodec));
            }
        }

        public string? AudioChannels
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(AudioChannels));
            }
        }

        /// <summary>The subtitle tracks muxed into the video.</summary>
        public string? Subtitles
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(Subtitles));
            }
        }

        public string? SubtitlesTooltip
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(SubtitlesTooltip));
            }
        }

        /// <summary>The subtitle files downloaded or placed beside the video: a second chip, apart from the embedded tracks.</summary>
        public string? ExternalSubtitles
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(ExternalSubtitles));
            }
        }

        public string? ExternalSubtitlesTooltip
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(ExternalSubtitlesTooltip));
            }
        }

        /// <summary>The probed running time as hh:mm:ss (a movie's TMDB minutes are a different property, Runtime).</summary>
        public string? Duration
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(Duration));
            }
        }

        public long FileSizeBytes
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(FileSizeBytes));
            }
        }

        public string? FileSize
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(FileSize));
            }
        }

        public string? FileSizeTooltip
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(FileSizeTooltip));
            }
        }

        /// <summary>Fills the display from the stream details of an XML metadata file; nothing changes when there are none.</summary>
        protected void SetStreamDetailsDisplay(StreamDetailsXML? streamDetails)
        {
            if (streamDetails == null)
            {
                return;
            }

            Resolution = StreamDetailsDisplayHelper.GetResolutionLabel(streamDetails.Height);
            VideoCodec = StreamDetailsDisplayHelper.GetVideoCodecDisplayName(streamDetails.VideoCodec);
            AspectRatio = StreamDetailsDisplayHelper.GetAspectRatioLabel(streamDetails.AspectRatio);
            AudioCodec = StreamDetailsDisplayHelper.GetAudioCodecDisplayName(streamDetails.AudioCodec);
            AudioChannels = StreamDetailsDisplayHelper.GetAudioChannelsLabel(streamDetails.AudioChannels);
            var subtitleTracks = streamDetails.Subtitles?.Select(s => (s.Language, s.Forced, Sdh: false)).ToList();
            Subtitles = StreamDetailsDisplayHelper.GetSubtitleLanguagesLabel(subtitleTracks);
            SubtitlesTooltip = StreamDetailsDisplayHelper.GetSubtitleLanguagesTooltip(subtitleTracks);
            Duration = StreamDetailsDisplayHelper.GetDurationLabel(streamDetails.DurationSeconds);
            FileSizeBytes = streamDetails.SourceFileSizeBytes;
            FileSize = StreamDetailsDisplayHelper.GetFileSizeLabel(streamDetails.SourceFileSizeBytes);
            FileSizeTooltip = StreamDetailsDisplayHelper.GetFileSizeTooltip(streamDetails.SourceFileSizeBytes);
        }

        /// <summary>Fills the display from the file information of an NFO file; nothing changes when it has no video stream.</summary>
        protected void SetStreamDetailsDisplay(FileInfoNFO? fileInfo)
        {
            VideoStreamDetailsNFO? video = fileInfo?.StreamDetails?.Video;
            if (video == null)
            {
                return;
            }

            Resolution = StreamDetailsDisplayHelper.GetResolutionLabel(video.Height);
            VideoCodec = StreamDetailsDisplayHelper.GetVideoCodecDisplayName(video.Codec);
            if (double.TryParse(video.Aspect, NumberStyles.Any, CultureInfo.InvariantCulture, out double aspectRatio))
            {
                AspectRatio = StreamDetailsDisplayHelper.GetAspectRatioLabel(aspectRatio);
            }

            Duration = StreamDetailsDisplayHelper.GetDurationLabel(video.DurationInSeconds);

            AudioStreamDetailsNFO? audio = fileInfo?.StreamDetails?.Audio;
            if (audio != null)
            {
                AudioCodec = StreamDetailsDisplayHelper.GetAudioCodecDisplayName(audio.Codec);
                AudioChannels = StreamDetailsDisplayHelper.GetAudioChannelsLabel(audio.Channels);
            }

            var subtitleTracks = fileInfo?.StreamDetails?.Subtitles?.Select(s => (s.Language, s.Forced, Sdh: false)).ToList();
            Subtitles = StreamDetailsDisplayHelper.GetSubtitleLanguagesLabel(subtitleTracks);
            SubtitlesTooltip = StreamDetailsDisplayHelper.GetSubtitleLanguagesTooltip(subtitleTracks);
        }

        /// <summary>
        /// Looks for subtitle files beside the video and shows them as the external subtitles chip. Recomputing is a cheap
        /// local directory scan, so it is simply called whenever the video or its metadata may have become available.
        /// </summary>
        protected void SetExternalSubtitlesDisplay(string? videoFilePath)
        {
            string? allowedSubtitles = Properties.Settings.Default.AllowedSubtitles;
            if (string.IsNullOrEmpty(videoFilePath) || string.IsNullOrEmpty(allowedSubtitles))
            {
                ExternalSubtitles = null;
                ExternalSubtitlesTooltip = null;
                return;
            }

            var tags = SubtitleSidecarHelper.GetExternalSubtitleLanguageTags(
                videoFilePath,
                allowedSubtitles.Split(';'),
                SubtitleSidecarHelper.ParseStorageLocation(Properties.Settings.Default.SubtitleStorageLocation),
                Properties.Settings.Default.CustomSubtitleFolder);

            ExternalSubtitles = StreamDetailsDisplayHelper.GetSubtitleLanguagesLabel(tags, StreamDetailsDisplayHelper.ExternalSubtitleChipInlineThreshold);
            ExternalSubtitlesTooltip = StreamDetailsDisplayHelper.GetSubtitleLanguagesTooltip(tags, "External Subtitles", StreamDetailsDisplayHelper.ExternalSubtitleChipInlineThreshold);
        }
    }
}
