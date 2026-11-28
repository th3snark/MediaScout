using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MediaScout.Models.NFO;
using MediaScout.Models.XML;

namespace MediaScout.Extensions
{
    public static class EpisodeXMLExtensions
    {
        public static void SaveNFO(this EpisodeXML episodeXML, string folderPath, string fileName) =>
            episodeXML.ToNFO().Save(episodeXML.GetNFOFilePath(folderPath, fileName));

        /// <summary>
        /// The .nfo of a video file that holds several episodes: one &lt;episodedetails&gt; block per episode, in one file, as Kodi
        /// documents for multi-episode files. A single episode is written exactly as <see cref="SaveNFO(EpisodeXML, string, string)"/> does.
        /// </summary>
        public static void SaveNFO(this IReadOnlyList<EpisodeXML> episodes, string folderPath, string fileName)
        {
            if (episodes.Count == 1)
            {
                episodes[0].SaveNFO(folderPath, fileName);
                return;
            }

            EpisodeNFO.SaveAll([.. episodes.Select(episode => episode.ToNFO())], episodes[0].GetNFOFilePath(folderPath, fileName));
        }

        public static EpisodeNFO ToNFO(this EpisodeXML episodeXML)
        {
            EpisodeNFO episodeNFO = new()
            {
                ID = episodeXML.ID,
                Title = episodeXML.EpisodeName,
                Rating = episodeXML.Rating,
                Season = episodeXML.SeasonNumber,
                Episode = episodeXML.EpisodeNumber,
                Plot = episodeXML.Overview,
                Aired = episodeXML.FirstAired,
                Credits = episodeXML.Writer,
                Director = episodeXML.Director,

                // The ID at TheTVDB in the form Kodi and Jellyfin read, beside the plain <id> above.
                UniqueIds = NfoTagSync.WithUniqueId(null, "tvdb", episodeXML.ID, makeDefault: true),
            };

            if (episodeXML.StreamDetails != null)
            {
                episodeNFO.FileInfo = new FileInfoNFO
                {
                    StreamDetails = new StreamDetailsNFO
                    {
                        Video = new VideoStreamDetailsNFO
                        {
                            Codec = episodeXML.StreamDetails.VideoCodec,
                            Aspect = episodeXML.StreamDetails.AspectRatio.ToString("0.00", CultureInfo.InvariantCulture),
                            Width = episodeXML.StreamDetails.Width,
                            Height = episodeXML.StreamDetails.Height,
                            DurationInSeconds = (int)Math.Round(episodeXML.StreamDetails.DurationSeconds)
                        },
                        Audio = !string.IsNullOrEmpty(episodeXML.StreamDetails.AudioCodec)
                            ? new AudioStreamDetailsNFO
                            {
                                Codec = episodeXML.StreamDetails.AudioCodec,
                                Language = episodeXML.StreamDetails.AudioLanguage,
                                Channels = episodeXML.StreamDetails.AudioChannels
                            }
                            : null,
                        Subtitles = episodeXML.StreamDetails.Subtitles?.Count > 0
                            ? episodeXML.StreamDetails.Subtitles.Select(s => new SubtitleStreamDetailsNFO { Language = s.Language, Forced = s.Forced }).ToList()
                            : null
                    }
                };
            }

            return episodeNFO;
        }
    }
}
