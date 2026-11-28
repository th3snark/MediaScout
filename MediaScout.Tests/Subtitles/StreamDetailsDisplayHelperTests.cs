using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    public class StreamDetailsDisplayHelperTests
    {
        [Fact]
        public void GetSubtitleLanguagesTooltip_DefaultLabel_UntruncatedReturnsSubtitles()
        {
            var tooltip = StreamDetailsDisplayHelper.GetSubtitleLanguagesTooltip([("en", false, false)]);

            Assert.Equal("Subtitles", tooltip);
        }

        [Fact]
        public void GetSubtitleLanguagesTooltip_CustomLabel_UntruncatedUsesThatLabel()
        {
            var tooltip = StreamDetailsDisplayHelper.GetSubtitleLanguagesTooltip([("en", false, false)], "External Subtitles");

            Assert.Equal("External Subtitles", tooltip);
        }

        [Fact]
        public void GetSubtitleLanguagesTooltip_CustomLabel_TruncatedUsesThatLabelAsHeading()
        {
            var tracks = new (string? Language, bool Forced, bool Sdh)[]
            {
                ("en", false, false), ("fr", false, false), ("de", false, false), ("es", false, false), ("it", false, false),
            };

            var tooltip = StreamDetailsDisplayHelper.GetSubtitleLanguagesTooltip(tracks, "External Subtitles");

            Assert.StartsWith("External Subtitles:\n", tooltip);
        }

        [Fact]
        public void GetSubtitleLanguagesTooltip_Empty_ReturnsNullRegardlessOfLabel()
        {
            Assert.Null(StreamDetailsDisplayHelper.GetSubtitleLanguagesTooltip([], "External Subtitles"));
        }

        // Regression test: a real bug found live - an SDH sidecar ("Movie.en.sdh.srt") was
        // indistinguishable from a plain Full sidecar in the External Subtitles chip, since the old
        // (Language, Forced) shape had no way to carry the SDH flag at all. Confirmed against
        // Inglourious Basterds (2009) - the SDH download silently vanished from the chip while the
        // Forced download for the same language showed correctly.
        [Fact]
        public void GetSubtitleLanguagesLabel_SdhTrack_LabeledDistinctlyFromFullAndForced()
        {
            var tracks = new (string? Language, bool Forced, bool Sdh)[]
            {
                ("en", false, false), ("en", true, false), ("en", false, true),
            };

            var label = StreamDetailsDisplayHelper.GetSubtitleLanguagesLabel(tracks);

            Assert.Equal("EN, EN (forced), EN (SDH)", label);
        }

        // Regression test: the External Subtitles chip blew out wide again live (Inglourious
        // Basterds, 2009) even with just a few language/variant combinations, since its entries are
        // wordier ("EN (forced)", "EN (SDH)") than the embedded chip's bare codes ("EN") that
        // SubtitleChipInlineThreshold=4 was tuned for. A lower inlineThreshold keeps the same
        // truncate-then-ToolTip strategy but triggers it sooner for this wordier chip.
        [Fact]
        public void GetSubtitleLanguagesLabel_ExternalThreshold_TruncatesSoonerThanDefault()
        {
            var tracks = new (string? Language, bool Forced, bool Sdh)[]
            {
                ("en", false, false), ("en", true, false), ("en", false, true),
            };

            var defaultLabel = StreamDetailsDisplayHelper.GetSubtitleLanguagesLabel(tracks);
            var externalLabel = StreamDetailsDisplayHelper.GetSubtitleLanguagesLabel(tracks, StreamDetailsDisplayHelper.ExternalSubtitleChipInlineThreshold);

            Assert.Equal("EN, EN (forced), EN (SDH)", defaultLabel); // under the default threshold (4) - not truncated
            Assert.Equal("EN, +2 more", externalLabel); // over the External threshold (2) - truncated
        }

        [Fact]
        public void GetSubtitleLanguagesTooltip_ExternalThreshold_ExpandsToFullListOnceTruncated()
        {
            var tracks = new (string? Language, bool Forced, bool Sdh)[]
            {
                ("en", false, false), ("en", true, false), ("en", false, true),
            };

            var tooltip = StreamDetailsDisplayHelper.GetSubtitleLanguagesTooltip(tracks, "External Subtitles", StreamDetailsDisplayHelper.ExternalSubtitleChipInlineThreshold);

            Assert.Equal("External Subtitles:\nEN, EN (forced), EN (SDH)", tooltip);
        }
    }
}
