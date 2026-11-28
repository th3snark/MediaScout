using System.Collections.Generic;
using System.Globalization;
using MediaScout.GUITypes;
using MediaScout.Helpers;
using MediaScout.Models.NFO;
using MediaScout.Models.XML;
using Xunit;

namespace MediaScout.Tests
{
    // The video details shown for a movie or an episode, filled from either metadata format.
    public class VideoDetailsDisplayTests
    {
        private sealed class Display : VideoDetailsDisplay
        {
            public void From(StreamDetailsXML? details) => SetStreamDetailsDisplay(details);

            public void From(FileInfoNFO? fileInfo) => SetStreamDetailsDisplay(fileInfo);
        }

        [Fact]
        public void XmlStreamDetailsFillEveryField()
        {
            Display sut = new();

            sut.From(new StreamDetailsXML
            {
                Height = 1080,
                VideoCodec = "h264",
                AspectRatio = 1.78,
                AudioCodec = "aac",
                AudioChannels = 6,
                DurationSeconds = 5400,
                SourceFileSizeBytes = 2_000_000_000,
            });

            Assert.Equal(StreamDetailsDisplayHelper.GetResolutionLabel(1080), sut.Resolution);
            Assert.Equal(StreamDetailsDisplayHelper.GetVideoCodecDisplayName("h264"), sut.VideoCodec);
            Assert.Equal(StreamDetailsDisplayHelper.GetAspectRatioLabel(1.78), sut.AspectRatio);
            Assert.Equal(StreamDetailsDisplayHelper.GetAudioCodecDisplayName("aac"), sut.AudioCodec);
            Assert.Equal(StreamDetailsDisplayHelper.GetAudioChannelsLabel(6), sut.AudioChannels);
            Assert.Equal(StreamDetailsDisplayHelper.GetDurationLabel(5400), sut.Duration);
            Assert.Equal(2_000_000_000, sut.FileSizeBytes);
            Assert.Equal(StreamDetailsDisplayHelper.GetFileSizeLabel(2_000_000_000), sut.FileSize);
        }

        [Fact]
        public void NoStreamDetailsLeaveTheDisplayAsItWas()
        {
            Display sut = new() { Resolution = "kept" };

            sut.From((StreamDetailsXML?)null);
            sut.From((FileInfoNFO?)null);
            sut.From(new FileInfoNFO());

            Assert.Equal("kept", sut.Resolution);
        }

        [Fact]
        public void NfoVideoAndAudioDetailsAreShown_AndAnUnreadableAspectIsLeftOut()
        {
            Display sut = new() { AspectRatio = "kept" };

            sut.From(new FileInfoNFO
            {
                StreamDetails = new StreamDetailsNFO
                {
                    Video = new VideoStreamDetailsNFO { Height = 720, Codec = "hevc", Aspect = "not a number", DurationInSeconds = 60 },
                    Audio = new AudioStreamDetailsNFO { Codec = "ac3", Channels = 2 },
                },
            });

            Assert.Equal(StreamDetailsDisplayHelper.GetResolutionLabel(720), sut.Resolution);
            Assert.Equal(StreamDetailsDisplayHelper.GetAudioChannelsLabel(2), sut.AudioChannels);
            Assert.Equal("kept", sut.AspectRatio);
        }

        [Fact]
        public void NfoAspectIsReadWithTheInvariantCulture()
        {
            Display sut = new();

            sut.From(new FileInfoNFO { StreamDetails = new StreamDetailsNFO { Video = new VideoStreamDetailsNFO { Aspect = 1.78.ToString(CultureInfo.InvariantCulture) } } });

            Assert.Equal(StreamDetailsDisplayHelper.GetAspectRatioLabel(1.78), sut.AspectRatio);
        }

        [Fact]
        public void ChangingADisplayValueAnnouncesIt()
        {
            Display sut = new();
            List<string?> changed = [];
            sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

            sut.Resolution = "1080p";
            sut.Resolution = "1080p";

            Assert.Equal(["Resolution", "Resolution"], changed);
        }
    }
}
