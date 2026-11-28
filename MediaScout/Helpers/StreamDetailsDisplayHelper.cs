using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MediaScout.Helpers
{
    // Pure formatting functions shared by the Movie/Episode File details panels (GUITypes/Movie.cs,
    // GUITypes/Episode.cs) and the File/Folder Naming placeholders (Scouts/MovieScout.cs,
    // Scouts/TVScout.cs), so display and naming never drift from each other. Generic (no Movie/TV-
    // specific references) for the same reason as VideoTechInfoHelper. Takes raw primitives (not
    // StreamDetailsXML) throughout so it works equally against either *XML.StreamDetails (the raw
    // probe result) or *NFO.FileInfo (the Kodi-schema mirror) - GUITypes/Movie.cs and
    // GUITypes/Episode.cs each populate their display properties from whichever one was actually loaded.
    public static class StreamDetailsDisplayHelper
    {
        public static string? GetResolutionLabel(int height)
        {
            if (height <= 0)
            {
                return null;
            }

            if (height >= 2160) { return "2160p"; }
            if (height >= 1080) { return "1080p"; }
            if (height >= 720) { return "720p"; }
            if (height >= 480) { return "480p"; }
            return "SD";
        }

        public static string? GetVideoCodecDisplayName(string? rawCodec)
        {
            if (String.IsNullOrEmpty(rawCodec)) { return null; }

            switch (rawCodec.ToLowerInvariant())
            {
                case "h264": return "H.264";
                case "hevc": return "H.265";
                case "mpeg4": return "MPEG-4";
                case "mpeg2video": return "MPEG-2";
                case "vc1": return "VC-1";
                case "vp9": return "VP9";
                case "av1": return "AV1";
                default: return rawCodec.ToUpperInvariant();
            }
        }

        public static string? GetAspectRatioLabel(double aspectRatio)
        {
            if (aspectRatio <= 0) { return null; }
            return String.Format(CultureInfo.InvariantCulture, "{0:0.00}:1", aspectRatio);
        }

        public static string? GetAudioCodecDisplayName(string? rawCodec)
        {
            if (String.IsNullOrEmpty(rawCodec)) { return null; }

            switch (rawCodec.ToLowerInvariant())
            {
                case "aac": return "AAC";
                case "ac3": return "DOLBY";
                case "eac3": return "DOLBY";
                case "dts": return "DTS";
                case "truehd": return "TRUEHD";
                case "mp3": return "MP3";
                case "flac": return "FLAC";
                case "pcm_s16le": return "PCM";
                default: return rawCodec.ToUpperInvariant();
            }
        }

        public static string? GetAudioChannelsLabel(int channels)
        {
            switch (channels)
            {
                case 0: return null;
                case 1: return "1.0";
                case 2: return "2.0";
                case 3: return "2.1";
                case 6: return "5.1";
                case 8: return "7.1";
                default: return String.Format(CultureInfo.InvariantCulture, "{0}ch", channels);
            }
        }

        // Beyond this many distinct entries, the chip switches from a full inline list to a truncated
        // "first, +N more" label - a heavily-subtitled release (some real-world MKVs mux in 30+
        // language tracks) would otherwise blow out the technical-info row's width. This is the
        // embedded-track "Subtitles" chip's default - its entries are almost always a bare 2-letter
        // code ("EN"), so more of them fit before the row is at risk. The External Subtitles chip
        // passes ExternalSubtitleChipInlineThreshold instead: its entries are usually variant-suffixed
        // ("EN (forced)", "DE (SDH)") and each downloaded language commonly has multiple variants, so
        // the same item COUNT produces much more actual width - confirmed live on Inglourious
        // Basterds (2009), where a handful of language/variant combinations alone were already wide
        // enough to blow out the row the same way the embedded chip's 30+ languages once did.
        private const int SubtitleChipInlineThreshold = 4;
        public const int ExternalSubtitleChipInlineThreshold = 2;

        // How many labels the full-detail ToolTip packs per line - keeps a 30+ language ToolTip a
        // short, wide-ish block instead of one line per language (which would make it absurdly tall).
        private const int SubtitleTooltipLabelsPerLine = 6;

        // Takes raw (language, forced, sdh) triples rather than SubtitleTrackXML/SubtitleStreamDetailsNFO
        // directly, per this file's documented intent - callers extract the raw values from whichever
        // of *XML.StreamDetails/*NFO.FileInfo was actually loaded before calling in (embedded tracks
        // have no SDH concept, so those callers always pass Sdh: false). Distinct is taken on the
        // formatted label (not the raw language alone) so a language present as both a full and a
        // forced-only or SDH track - a common bilingual-release pattern - still shows as separate
        // chips worth of text rather than collapsing into one. inlineThreshold defaults to the
        // embedded chip's value; pass ExternalSubtitleChipInlineThreshold for the External chip.
        public static string? GetSubtitleLanguagesLabel(IEnumerable<(string? Language, bool Forced, bool Sdh)>? tracks, int inlineThreshold = SubtitleChipInlineThreshold)
        {
            List<string> labels = FormatSubtitleLabels(tracks);
            if (labels.Count == 0) { return null; }

            if (labels.Count <= inlineThreshold)
            {
                return String.Join(", ", labels);
            }

            return String.Format(CultureInfo.InvariantCulture, "{0}, +{1} more", labels[0], labels.Count - 1);
        }

        // Companion to GetSubtitleLanguagesLabel. When the chip already shows the full list (count <=
        // inlineThreshold), the ToolTip has nothing to add over just naming the chip, so it matches
        // every other chip in this panel - a plain static label (e.g. "Audio Codec"), not a repeat of
        // the value already visible. Only once the chip itself truncates does the ToolTip earn its
        // keep, expanding into the full "Subtitles:" list, a few labels per line via
        // SubtitleTooltipLabelsPerLine so a 30+ language release stays a short, wide-ish block rather
        // than one line per language. WPF's TextBlock.Text renders embedded '\n' as line breaks, so a
        // plain string binding is enough - no ToolTip XAML template needed.
        // chipLabel names the concept being shown ("Subtitles" for embedded tracks, "External
        // Subtitles" for downloaded/hand-placed sidecar files) - both the untruncated plain label and
        // the truncated "<Label>:\n..." block use it, so the two chip kinds never look interchangeable
        // even though they share this exact formatting/truncation logic. inlineThreshold must match
        // whatever was passed to GetSubtitleLanguagesLabel for the same tracks, so the two stay
        // consistent about when the chip is considered "truncated."
        public static string? GetSubtitleLanguagesTooltip(IEnumerable<(string? Language, bool Forced, bool Sdh)>? tracks, string chipLabel = "Subtitles", int inlineThreshold = SubtitleChipInlineThreshold)
        {
            List<string> labels = FormatSubtitleLabels(tracks);
            if (labels.Count == 0) { return null; }

            if (labels.Count <= inlineThreshold)
            {
                return chipLabel;
            }

            IEnumerable<string> lines = labels
                .Select((label, index) => new { label, index })
                .GroupBy(x => x.index / SubtitleTooltipLabelsPerLine)
                .Select(g => String.Join(", ", g.Select(x => x.label)));

            return chipLabel + ":\n" + String.Join("\n", lines);
        }

        private static List<string> FormatSubtitleLabels(IEnumerable<(string? Language, bool Forced, bool Sdh)>? tracks)
        {
            if (tracks == null) { return []; }

            return tracks
                .Select(t =>
                {
                    string lang = String.IsNullOrEmpty(t.Language) ? "Unknown" : t.Language.ToUpperInvariant();
                    if (t.Forced) { return lang + " (forced)"; }
                    if (t.Sdh) { return lang + " (SDH)"; }
                    return lang;
                })
                .Distinct()
                .ToList();
        }

        public static string? GetDurationLabel(double durationSeconds)
        {
            if (durationSeconds <= 0) { return null; }
            return TimeSpan.FromSeconds(durationSeconds).ToString(@"hh\:mm\:ss");
        }

        public static string? GetFileSizeLabel(long bytes)
        {
            if (bytes <= 0) { return null; }

            string[] units = { "B", "KB", "MB", "GB" };
            double size = bytes;
            int unitIndex = 0;
            while (size >= 1024 && unitIndex < units.Length - 1)
            {
                size /= 1024;
                unitIndex++;
            }

            return String.Format(CultureInfo.InvariantCulture, "{0:0.##} {1}", size, units[unitIndex]);
        }

        // ToolTip is typed object in WPF, so a Binding's StringFormat is silently ignored when bound
        // directly to it (StringFormat only auto-applies when the target property is string) - this
        // pre-formats the full byte count so XAML can bind ToolTip straight to the finished string.
        public static string? GetFileSizeTooltip(long bytes)
        {
            if (bytes <= 0) { return null; }
            return String.Format(CultureInfo.InvariantCulture, "Size on disk: {0:N0} bytes", bytes);
        }

        public static string GetEpisodeCountLabel(int count)
        {
            return String.Format(CultureInfo.InvariantCulture, "Episode Count: {0}", count);
        }

        // Distinct wording from GetFileSizeTooltip (which describes a single file) so the season-total
        // chip's tooltip doesn't read as if it were one file's size.
        public static string? GetTotalFileSizeTooltip(long bytes)
        {
            if (bytes <= 0) { return null; }
            return String.Format(CultureInfo.InvariantCulture, "Total size on disk: {0:N0} bytes", bytes);
        }

        // Shared by MovieScout/TVScout's naming-placeholder token builders. Uses a FIXED,
        // non-user-configurable replacement (FileSystemHelper.SanitizeFileNameComponent) rather than
        // the user's own FileNameReplaceChar setting - AspectRatio's "2.40:1" display format always
        // contains a colon, and this guards every tech-info naming token the same way, independent of
        // whatever the user picked for general invalid-character replacement.
        public static string SanitizeForNaming(string? value)
        {
            return FileSystemHelper.SanitizeFileNameComponent(value) ?? "";
        }
    }
}
