using System.Collections.Generic;
using System.Xml.Serialization;

namespace MediaScout.Models.NFO
{
    // Kodi's real <fileinfo><streamdetails> schema (tag names matter here, unlike StreamDetailsXML's
    // bespoke tags - this is what lets Kodi skip its own ffprobe scan and trust this NFO instead).
    public class FileInfoNFO
    {
        [XmlElement("streamdetails")]
        public StreamDetailsNFO? StreamDetails { get; set; }
    }

    public class StreamDetailsNFO
    {
        [XmlElement("video")]
        public VideoStreamDetailsNFO? Video { get; set; }

        [XmlElement("audio")]
        public AudioStreamDetailsNFO? Audio { get; set; }

        [XmlElement("subtitle")]
        public List<SubtitleStreamDetailsNFO>? Subtitles { get; set; }
    }

    public class VideoStreamDetailsNFO
    {
        [XmlElement("codec")]
        public string? Codec { get; set; }

        [XmlElement("aspect")]
        public string? Aspect { get; set; }

        [XmlElement("width")]
        public int Width { get; set; }

        [XmlElement("height")]
        public int Height { get; set; }

        [XmlElement("durationinseconds")]
        public int DurationInSeconds { get; set; }
    }

    public class AudioStreamDetailsNFO
    {
        [XmlElement("codec")]
        public string? Codec { get; set; }

        [XmlElement("language")]
        public string? Language { get; set; }

        [XmlElement("channels")]
        public int Channels { get; set; }
    }

    public class SubtitleStreamDetailsNFO
    {
        [XmlElement("language")]
        public string? Language { get; set; }

        // Not part of Kodi's documented <subtitle> schema (only <language> is) - Kodi ignores unknown
        // child elements, so this rides along harmlessly purely so MediaScout can redisplay the forced
        // flag after reloading an already-saved NFO, without re-probing the video file.
        [XmlElement("forced")]
        public bool Forced { get; set; }
    }
}
