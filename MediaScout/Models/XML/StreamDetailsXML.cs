using System.Collections.Generic;
using System.Xml.Serialization;

namespace MediaScout.Models.XML
{
    // Technical info read directly from a video file's own stream headers (via ffprobe), as opposed
    // to the rest of MovieXML/EpisodeXML (both carry a StreamDetails property of this type), which is
    // entirely TMDB/TVDB-sourced descriptive metadata. SourceFileSizeBytes is the staleness key
    // VideoTechInfoHelper.ResolveAsync compares against - not the file's path or name, since those
    // change routinely during Process (renames/moves) without the underlying video content changing.
    // See MovieScout.ResolveStreamDetailsAsync/TVScout.ResolveEpisodeStreamDetailsAsync for how this
    // is populated/reused.
    public class StreamDetailsXML
    {
        [XmlElement("SourceFileSizeBytes")]
        public long SourceFileSizeBytes { get; set; }

        [XmlElement("VideoCodec")]
        public string? VideoCodec { get; set; }

        [XmlElement("Width")]
        public int Width { get; set; }

        [XmlElement("Height")]
        public int Height { get; set; }

        [XmlElement("AspectRatio")]
        public double AspectRatio { get; set; }

        [XmlElement("DurationSeconds")]
        public double DurationSeconds { get; set; }

        [XmlElement("FrameRate")]
        public double? FrameRate { get; set; }

        [XmlElement("AudioCodec")]
        public string? AudioCodec { get; set; }

        [XmlElement("AudioChannels")]
        public int AudioChannels { get; set; }

        [XmlElement("AudioLanguage")]
        public string? AudioLanguage { get; set; }

        [XmlArray("Subtitles")]
        [XmlArrayItem("Subtitle")]
        public List<SubtitleTrackXML>? Subtitles { get; set; }
    }

    // One embedded subtitle track's raw probe result (e.g. a soft-subbed MKV's muxed-in streams) -
    // as opposed to MediaScout.MetadataService.OpenSubtitles, which downloads external .srt files.
    public class SubtitleTrackXML
    {
        [XmlElement("Codec")]
        public string? Codec { get; set; }

        [XmlElement("Language")]
        public string? Language { get; set; }

        [XmlElement("Forced")]
        public bool Forced { get; set; }
    }
}
