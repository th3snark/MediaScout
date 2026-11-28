using System;
using System.Globalization;
using System.Linq;
using MediaScout.Helpers;
using MediaScout.Models.NFO;
using MediaScout.Models.XML;

namespace MediaScout.Extensions
{
    public static class MovieXMLExtensions
    {
        public static void SaveNFO(this MovieXML movieXml, string folderPath)
        {
            MovieNFO movieNFO = new()
            {
                Title = movieXml.Title,
                Rating = movieXml.Rating,
                Year = movieXml.Year,
                Plot = movieXml.Overview,
                TagLine = movieXml.TagLines.Count == 0 ? null : movieXml.TagLines[0],
                RunTime = movieXml.RunTime,
                ID = movieXml.ID,
                MPAA = movieXml.MPAA,
                Studio = ListHelper.BuildStringFromStudioEnumerable(movieXml.Studios),
                Genre = ListHelper.BuildStringFromGenreEnumerable(movieXml.Genres),
                Director = ListHelper.BuildStringFromPersonEnumerable(movieXml.Persons, "Director"),
                Credits = ListHelper.BuildStringFromPersonEnumerable(movieXml.Persons, "Writer"),

                // The newer tags Kodi, Plex's NFO agent and Jellyfin read, written beside the older ones above: the IDs at TMDB and
                // IMDb, the rating with its source and vote count, and the full release date.
                Premiered = IsFullDate(movieXml.ReleaseDate) ? movieXml.ReleaseDate : null,
                UniqueIds = NfoTagSync.WithUniqueId(NfoTagSync.WithUniqueId(null, "tmdb", movieXml.ID, makeDefault: true), "imdb", movieXml.IMDBID, makeDefault: false),
                Ratings = NfoTagSync.WithRating(null, "themoviedb", movieXml.Rating, movieXml.RatingCount),
            };

            foreach (PersonXML personXML in movieXml.Persons)
            {
                if (personXML.Type == "Actor")
                {
                    movieNFO.Actors.Add(new PersonNFO()
                    {
                        Name = personXML.Name,
                        Role = personXML.Role,
                        Thumb = personXML.Thumb
                    });
                }
            }

            if (movieXml.StreamDetails != null)
            {
                movieNFO.FileInfo = new FileInfoNFO
                {
                    StreamDetails = new StreamDetailsNFO
                    {
                        Video = new VideoStreamDetailsNFO
                        {
                            Codec = movieXml.StreamDetails.VideoCodec,
                            Aspect = movieXml.StreamDetails.AspectRatio.ToString("0.00", CultureInfo.InvariantCulture),
                            Width = movieXml.StreamDetails.Width,
                            Height = movieXml.StreamDetails.Height,
                            DurationInSeconds = (int)System.Math.Round(movieXml.StreamDetails.DurationSeconds)
                        },
                        Audio = !string.IsNullOrEmpty(movieXml.StreamDetails.AudioCodec)
                            ? new AudioStreamDetailsNFO
                            {
                                Codec = movieXml.StreamDetails.AudioCodec,
                                Language = movieXml.StreamDetails.AudioLanguage,
                                Channels = movieXml.StreamDetails.AudioChannels
                            }
                            : null,
                        Subtitles = movieXml.StreamDetails.Subtitles?.Count > 0
                            ? movieXml.StreamDetails.Subtitles.Select(s => new SubtitleStreamDetailsNFO { Language = s.Language, Forced = s.Forced }).ToList()
                            : null
                    }
                };
            }

            movieNFO.Save(movieXml.GetNFOFilePath(folderPath));
        }

        // Only a complete yyyy-mm-dd date is written as <premiered>; anything else is left to the year.
        private static bool IsFullDate(string? date) =>
            date is { Length: 10 } && DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
    }
}
