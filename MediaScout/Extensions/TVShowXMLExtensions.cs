using MediaScout.Helpers;
using MediaScout.Models.NFO;
using MediaScout.Models.XML;

namespace MediaScout.Extensions
{
    public static class TVShowXMLExtensions
    {
        public static void SaveNFO(this TVShowXML tvShowXML, string folderPath)
        {
            TVShowNFO tvShowNFO = new()
            {
                Title = tvShowXML.Title,
                Rating = tvShowXML.Rating,
                Year = tvShowXML.Year,
                Plot = tvShowXML.Overview,
                TagLine = tvShowXML.TagLine,
                RunTime = tvShowXML.RunTime,
                MPAA = tvShowXML.ContentRating,
                ID = tvShowXML.ID,
                Premiered = tvShowXML.FirstAired,
                Status = tvShowXML.Status,
                Studio = tvShowXML.Network,
                Genre = tvShowXML.Genre,
                Director = ListHelper.BuildStringFromPersonEnumerable(tvShowXML.Persons, "Director"),
                Credits = ListHelper.BuildStringFromPersonEnumerable(tvShowXML.Persons, "Writer"),

                // The newer tags Kodi, Plex's NFO agent and Jellyfin read, written beside the older ones above: the IDs at TheTVDB and
                // IMDb, and the rating (it comes from TMDB) with its vote count.
                UniqueIds = NfoTagSync.WithUniqueId(NfoTagSync.WithUniqueId(null, "tvdb", tvShowXML.ID, makeDefault: true), "imdb", tvShowXML.IMDBID, makeDefault: false),
                Ratings = NfoTagSync.WithRating(null, "themoviedb", tvShowXML.Rating, tvShowXML.RatingCount),
            };

            foreach (PersonXML personXML in tvShowXML.Persons)
            {
                if (personXML.Type == "Actor" || personXML.Type == "Guest")
                {
                    tvShowNFO.Actors.Add(new PersonNFO()
                    {
                        Name = personXML.Name,
                        Role = personXML.Role,
                        Thumb = personXML.Thumb
                    });
                }
            }

            foreach (var season in tvShowXML.Seasons.Values)
            {
                if (season.ID > 0 && !string.IsNullOrWhiteSpace(season.Name))
                {
                    tvShowNFO.NamedSeasons.Add(new NamedSeasonNFO() { Number = season.ID, Name = season.Name });
                }
            }

            tvShowNFO.Save(tvShowXML.GetNFOFilePath(folderPath));
        }

        public static void SaveNFO(this SeasonXML seasonXML, string seasonFolderPath)
        {
            SeasonNFO seasonNFO = new()
            {
                Title = seasonXML.Name,
                Plot = seasonXML.Overview,
                SeasonNumber = seasonXML.ID.ToString(System.Globalization.CultureInfo.InvariantCulture),
            };

            seasonNFO.Save(GetSeasonNFOFilePath(seasonFolderPath));
        }

        public static string GetSeasonNFOFilePath(string seasonFolderPath) =>
            System.IO.Path.Combine(seasonFolderPath, "season.nfo");
    }
}
