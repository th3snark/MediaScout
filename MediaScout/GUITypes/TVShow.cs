using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MediaScout.Enums;
using MediaScout.Helpers;
using MediaScout.Models.NFO;
using MediaScout.Models.XML;
using MediaScout.Properties;

namespace MediaScout.GUITypes
{
    public class TVShow : MetadataItem
    {
        // List rows are these objects; UI automation and screen readers announce a row by ToString(), which would otherwise be the type name.
        public override string ToString() => Name ?? string.Empty;

        private TitleOverridesStore.Status _overrideStatus = TitleOverridesStore.Status.None;

        public TVShow(string folderPath, string folderName, bool isUnsortedEpisodeCollection)
        {
            (IsUnsortedEpisodeCollection, FolderPath, FolderName, Name) = (isUnsortedEpisodeCollection, folderPath, folderName, folderName);
            LoadSeasons();
            MetadataChanged = false;
        }

        public bool IsDeleted { get; set; }

        public string? XMLFile { get; set; }

        public string? NFOFile { get; set; }

        public bool IsUnsortedEpisodeCollection
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged("IsUnsortedEpisode");
            }
        }

        // The two metadata formats are kept side by side. Loading either one copies what it says into the show.
        public TVShowXML TVShowXML
        {
            get;
            set
            {
                field = value;
                Adopt(value.ID, value.Title, value.Overview, value.FirstAired, value.Rating, value.Genre, value.Network);
                if (value.Persons != null)
                {
                    ObservableCollection<Person> actors = [];
                    ObservableCollection<Person> guests = [];
                    ObservableCollection<Person> crew = [];
                    (ActorCollection, GuestCollection, CrewCollection) = (actors, guests, crew);
                    foreach (PersonXML personXML in ListHelper.DistinctByPerson(value.Persons))
                    {
                        Person person = new(personXML.Name, personXML.Type, personXML.Role, this);
                        ObservableCollection<Person> group = personXML.Type switch
                        {
                            "Actor" => actors,
                            "Guest" => guests,
                            "Crew" => crew,
                            _ => throw new Exception("Unsupported person type"),
                        };
                        group.Add(person);
                    }
                }

                OnPropertyChanged(nameof(TVShowXML));
            }
        } = new();

        public TVShowNFO TVShowNFO
        {
            get;
            set
            {
                field = value;
                Adopt(value.ID, value.Title, value.Plot, value.Aired, value.Rating, value.Genre, value.Studio);
                if (value.Actors is { Count: > 0 })
                {
                    ActorCollection = [];
                    foreach (PersonNFO personNFO in value.Actors)
                    {
                        ActorCollection.Add(new Person(personNFO.Name, "Actor", personNFO.Role, this));
                    }
                }

                OnPropertyChanged(nameof(TVShowNFO));
                // Seasons are built in the constructor, before tvshow.nfo is read, so their Kodi
                // <namedseason> fallback title can only be resolved now that the NFO is here.
                if (SeasonCollection != null)
                {
                    foreach (Season season in SeasonCollection)
                    {
                        season.LoadSeasonText();
                    }
                }
            }
        } = new();

        // Taking values from a loaded file goes through the same properties as an edit, so they reach both formats.
        private void Adopt(string? id, string? title, string? overview, string? firstAired, string? rating, string? genre, string? network)
        {
            (ID, Name, Overview, FirstAired) = (id, title, overview, firstAired);
            if (!string.IsNullOrEmpty(rating))
            {
                Rating = decimal.Parse(rating);
            }

            GenreCollection = [with(ListHelper.BuildGenreArrayFromString(genre))];
            NetworkCollection = [with(ListHelper.BuildStudioArrayFromString(network))];
        }

        // ID/Name/Overview/FirstAired/Rating/GenreCollection/NetworkCollection all cascade into BOTH
        // TVShowXML and TVShowNFO unconditionally, regardless of SaveMyMoviesMeta/SaveXBMCMeta - see
        // Movie.cs's equivalent comment on its ID setter for why.
        public string? ID
        {
            get;
            set
            {
                field = value;
                (TVShowXML.ID, TVShowNFO.ID) = (value, value);
                MarkChanged();
                OnPropertyChanged(nameof(ID));
                RefreshOverrideStatus();
            }
        }

        // Whether this title's per-title naming overrides sidecar applies to its current match - drives
        // the list badge. Re-evaluated whenever the match ID or folder changes, and by the Naming
        // Overrides dialog after a save/clear.
        public TitleOverridesStore.Status OverrideStatus
        {
            get { return _overrideStatus; }
            private set
            {
                if (_overrideStatus != value)
                {
                    _overrideStatus = value;
                    OnPropertyChanged("OverrideStatus");
                }
            }
        }

        public void RefreshOverrideStatus()
        {
            if (string.IsNullOrEmpty(FolderPath))
            {
                OverrideStatus = TitleOverridesStore.Status.None;
                return;
            }

            // A title in the list has not had Load() run yet, so its match ID is unknown until it is selected. Read the
            // saved ID quietly (only when overrides exist) instead of calling active overrides "ignored" in the list.
            Models.TitleOverrides? overrides = TitleOverridesStore.Load(FolderPath);
            OverrideStatus = TitleOverridesStore.Evaluate(overrides, string.IsNullOrEmpty(ID) && overrides != null ? PeekSavedId() : ID);
        }

        // The ID stored in series.xml, else tvshow.nfo - the same order Load() uses - without touching any property or
        // showing the "failed to load" message a corrupt file would give Load().
        private string? PeekSavedId() =>
            MetadataFileHelper.PeekSavedId<TVShowXML, TVShowNFO>(XMLFile, NFOFile, xml => xml.ID, nfo => nfo.ID);

        public string? Name
        {
            get;
            set
            {
                field = value;
                SearchTerm = value;
                (TVShowXML.Title, TVShowNFO.Title) = (value, value);
                MarkChanged();
                OnPropertyChanged(nameof(Name));
            }
        }

        public string? Overview
        {
            get;
            set
            {
                field = value;
                (TVShowXML.Overview, TVShowNFO.Plot) = (value, value);
                MarkChanged();
                OnPropertyChanged(nameof(Overview));
            }
        }

        public string? FirstAired
        {
            get;
            set
            {
                field = value;
                if (!string.IsNullOrEmpty(value))
                {
                    Year = value[..4];
                }

                (TVShowXML.FirstAired, TVShowNFO.Aired) = (value, value);
                MarkChanged();
                OnPropertyChanged(nameof(FirstAired));
            }
        }

        public decimal Rating
        {
            get;
            set
            {
                field = value;
                (TVShowXML.Rating, TVShowNFO.Rating) = (value.ToString(), value.ToString());
                MarkChanged();
                OnPropertyChanged(nameof(Rating));
            }
        }

        // A show is listed before its metadata is loaded (that happens when it is selected), so searching by genre reads the
        // genres from its metadata files, once, instead of waiting for it to be selected.
        private IReadOnlyList<string>? _genresOnDisk;

        /// <summary>The names of the show's genres: those already loaded, else the ones saved in its metadata files.</summary>
        public IEnumerable<string?> GenreNames => GenreCollection is { Count: > 0 }
            ? GenreCollection.Select(genre => genre.Name)
            : _genresOnDisk ??= MetadataFileHelper.PeekGenres<TVShowXML, TVShowNFO>(XMLFile, NFOFile,
                xml => ListHelper.BuildGenreArrayFromString(xml.Genre).Select(genre => genre.Name),
                nfo => ListHelper.BuildGenreArrayFromString(nfo.Genre).Select(genre => genre.Name));

        public ObservableCollection<GenreXML>? GenreCollection
        {
            get;
            set
            {
                field = value;
                _genresOnDisk = null;
                string genres = ListHelper.BuildStringFromGenreEnumerable(value);
                (TVShowXML.Genre, TVShowNFO.Genre) = (genres, genres);
                MarkChanged();
                OnPropertyChanged(nameof(GenreCollection));
            }
        }

        public ObservableCollection<StudioXML>? NetworkCollection
        {
            get;
            set
            {
                field = value;
                string networks = ListHelper.BuildStringFromStudioEnumerable(value);
                (TVShowXML.Network, TVShowNFO.Studio) = (networks, networks);
                MarkChanged();
                OnPropertyChanged(nameof(NetworkCollection));
            }
        }

        public string? Year
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(Year));
            }
        }

        public string? FolderName
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(FolderName));
            }
        }

        public string? FolderPath
        {
            get;
            set
            {
                field = value;
                XMLFile = Path.Combine(field!, "series.xml");
                NFOFile = Path.Combine(field!, "tvshow.nfo");
                OnPropertyChanged(nameof(FolderPath));
                RefreshOverrideStatus();
            }
        }

        public string? Poster
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(Poster));
            }
        }

        public string? Backdrop
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(Backdrop));
            }
        }

        public string? Banner
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(Banner));
            }
        }

        /// <summary>What a metadata search looks for; the name until it is changed.</summary>
        public string? SearchTerm
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(SearchTerm));
            }
        }

        public ObservableCollection<Season>? SeasonCollection
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(SeasonCollection));
            }
        }

        public ObservableCollection<Episode>? UnsortedEpisodeCollection
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(UnsortedEpisodeCollection));
            }
        }

        public ObservableCollection<Person>? ActorCollection
        {
            get;
            set
            {
                field = value;
                MarkChanged();
                OnPropertyChanged(nameof(ActorCollection));
            }
        }

        public ObservableCollection<Person>? GuestCollection
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(GuestCollection));
            }
        }

        public ObservableCollection<Person>? CrewCollection
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(CrewCollection));
            }
        }

        // Returns a file path, not a decoded image - ImageUserControl.SourcePath loads and decodes
        // it asynchronously. Preserves the on-disk probe order and the Poster/Backdrop/Banner
        // side-effect assignment the old GetImage(TVShowPosterType) had, minus the synchronous decode.
        //
        // Deliberately does NOT require the file to already exist for Poster/Banner, or for
        // whichever Backdrop destination is enabled in Settings: SourcePath being set to the
        // eventual destination (even before it exists) is what lets ImageUserControl's per-file
        // live-reload (ImageFileChangedMessage, fired once ImageDownloadHelper actually saves that
        // exact path) pick the image up as soon as Process/Fetch downloads it, instead of only
        // appearing after a full reselect. ImageUserControl already renders a placeholder for a
        // SourcePath whose file doesn't exist yet, so this has no visual effect until the file
        // actually appears.
        public string? ResolveImagePath(TVShowPosterType tvShowPosterType) => tvShowPosterType switch
        {
            TVShowPosterType.Poster => Poster = Path.Combine(FolderPath!, "folder.jpg"),
            TVShowPosterType.Backdrop => ResolveBackdropPath(),
            TVShowPosterType.Banner => Banner = Path.Combine(FolderPath!, "banner.jpg"),
            _ => null,
        };

        // An existing backdrop wins, and detecting it is unconditional - see TVShow.Load()'s equivalent comment. Without one, the
        // path points at where the next write will land, so only that fallback follows the current save settings.
        private string? ResolveBackdropPath()
        {
            Properties.Settings settings = Properties.Settings.Default;
            string? path = FileSystemHelper.FindExistingBackdrop(FolderPath!, settings.SaveMyMoviesMeta, settings.SaveXBMCMeta)
                ?? (settings.SaveMyMoviesMeta ? Path.Combine(FolderPath!, "backdrop.jpg")
                : settings.SaveXBMCMeta ? Path.Combine(FolderPath!, "fanart.jpg")
                : null);

            if (path != null)
            {
                Backdrop = path;
            }

            return path;
        }

        // Detecting previously-collected metadata on disk is deliberately unconditional - the
        // SaveMyMoviesMeta/SaveXBMCMeta settings only control what gets WRITTEN going forward
        // (Process/Fetch/Save), not whether the app can see metadata a prior run already saved.
        // When both formats are on disk the one written last wins, so a leftover from a format
        // that has since been switched off cannot hide a re-match saved in the current one.
        public void Load()
        {
            bool loaded = MetadataFileHelper.LoadNewestFirst(XMLFile, NFOFile, LoadFromXML, LoadFromNFO);

            SyncActorsBetweenFormats();

            foreach (ObservableCollection<Person>? people in new[] { ActorCollection, GuestCollection, CrewCollection })
            {
                RefreshThumbs(null, people);
            }

            // What was just read is what is saved, so a successful load leaves nothing to save.
            MetadataChanged &= !loaded;
        }

        // See Movie.SyncActorsBetweenFormats. Load() reads series.xml first and tvshow.nfo only when that fails, so the
        // other model usually has no actors; copy them across when the other side has none, never overwriting a list
        // that has entries. The NFO carries no guests or crew.
        private void SyncActorsBetweenFormats()
        {
            if (TVShowNFO.Actors.Count == 0 && TVShowXML.Persons.Count != 0)
            {
                foreach (PersonXML person in TVShowXML.Persons.Where(p => p.Type == "Actor"))
                {
                    TVShowNFO.Actors.Add(new PersonNFO { Name = person.Name, Role = person.Role, Thumb = person.Thumb });
                }
            }
            else if (TVShowXML.Persons.Count == 0 && TVShowNFO.Actors.Count != 0)
            {
                foreach (PersonNFO actor in TVShowNFO.Actors)
                {
                    TVShowXML.Persons.Add(new PersonXML { Name = actor.Name, Type = "Actor", Role = actor.Role, Thumb = actor.Thumb });
                }
            }
        }

        public bool LoadFromXML() => LoadMetadataFile<TVShowXML>(XMLFile, xml => TVShowXML = xml);

        public bool LoadFromNFO() => LoadMetadataFile<TVShowNFO>(NFOFile, nfo => TVShowNFO = nfo);

        public string? GetSearchTerm(string? searchTerm) => SearchTermHelper.GetSearchTerm(searchTerm);

        public string? GetSearchTerm() => GetSearchTerm(Name);

        /// <summary>The last four-digit number in the folder name, unless the year is already known.</summary>
        public string? GetYearFromFolder()
        {
            if (Year != null)
            {
                return Year;
            }

            MatchCollection fourDigitNumbers = Regex.Matches(ProviderIdTags.Strip(Name!), @"\d{4}"); // an ID tag's digits are not a year
            return fourDigitNumbers.Count > 0 ? Year = fourDigitNumbers[^1].Value : null;
        }

        /// <summary>The year from the folder name, else from the saved metadata.</summary>
        public string? GetYear() => GetYearFromFolder() ?? YearFromMetadata();

        private string? YearFromMetadata()
        {
            Load();
            return Year;
        }

        public void LoadSeasons()
        {
            SeasonCollection = [];

            // Episode files sitting directly in the show's folder make an "Unsorted Episodes" season of their own.
            bool hasLooseEpisodes = EpisodeFiles().Any();
            if (IsUnsortedEpisodeCollection || hasLooseEpisodes)
            {
                Season unsorted = new(FolderPath!, "Unsorted Episodes", this, hasLooseEpisodes);
                SeasonCollection.Add(unsorted);
                LoadUnsortedEpisodes(unsorted);
            }

            if (IsUnsortedEpisodeCollection)
            {
                return;
            }

            AddSeasonFolders();
        }

        // A show sorted into folders gets a season for each folder that looks like one, in season order.
        private void AddSeasonFolders()
        {
            // Keyword-based detection mirrors TVScout.ProcessSeasonDirectory's primary check - a
            // pipe-separated list of literal keywords, each Regex.Escape'd so a user's text can
            // never be interpreted as regex syntax, wrapped in a non-capturing group.
            string[] seasonKeywords = FileSystemHelper.SplitKeywordList(Settings.Default.SeasonFolderName ?? string.Empty);
            string seasonAlternation = string.Join("|", Array.ConvertAll(seasonKeywords, Regex.Escape));
            Regex regexSeasons = new($"(?:{seasonAlternation}).{{0,1}}([0-9]+)", RegexOptions.IgnoreCase);

            string[] specialsKeywords = FileSystemHelper.SplitKeywordList(Settings.Default.SpecialsFolderName ?? string.Empty);

            // Fallback for a Specials folder already renamed under a customized Special Format
            // that no longer overlaps with the Specials Keyword above - e.g. "{0} - Specials".
            // Unlike TVScout's own fallback, this doesn't know the show's real Series Name or a
            // season's Start/End Year yet (this runs before any metadata is loaded), so it
            // matches the Format's shape rather than an exact recomputed name - see
            // FileSystemHelper.BuildSpecialsFolderDetectionRegex.
            //
            // The same shape-matching applies to the Season Format, for a folder with no Season
            // keyword in it (a format of "{1}" gives "2023"). That format is the title's own when its
            // overrides apply, else the global one, so listing agrees with what Process names.
            int seasonNumZeroPadding = Int32.TryParse(Settings.Default.SeasonFolderNumZeroPadding, out int padding) ? padding : 0;
            Regex regexSpecialFormat = FileSystemHelper.BuildSpecialsFolderDetectionRegex(Settings.Default.SpecialNameFormat ?? string.Empty, seasonNumZeroPadding);
            Regex? regexSeasonFormat = FileSystemHelper.BuildSeasonFolderDetectionRegex(GetEffectiveSeasonFormat(), seasonNumZeroPadding);

            foreach (DirectoryInfo directoryInfo in new DirectoryInfo(FolderPath!).GetDirectories())
            {
                bool isSeason = regexSeasons.Matches(directoryInfo.Name).Count > 0;
                bool isSpecials = Array.Exists(specialsKeywords, k => string.Equals(directoryInfo.Name, k, StringComparison.OrdinalIgnoreCase));

                if (!isSeason && !isSpecials && regexSpecialFormat.IsMatch(directoryInfo.Name))
                {
                    isSpecials = true;
                }

                if (!isSeason && !isSpecials && regexSeasonFormat != null && regexSeasonFormat.IsMatch(directoryInfo.Name))
                {
                    isSeason = true;
                }

                // A Specials folder named under an earlier Special Format, which Process will rename to the current one.
                if (!isSeason && !isSpecials && FileSystemHelper.HasSpecialsKeyword(directoryInfo.Name, Settings.Default.SpecialsFolderName))
                {
                    isSpecials = true;
                }

                if (isSeason || isSpecials)
                {
                    Season season = new(directoryInfo.FullName, directoryInfo.Name, this, false);
                    SeasonCollection!.Add(season);
                }
            }

            // GetDirectories() lists by name, so "Season 10" precedes "Season 2"; order by number instead.
            List<Season> ordered = [.. SeasonCollection!];
            ordered.Sort(Season.DisplayOrder);
            SeasonCollection = [.. ordered];
        }

        // The Season Name Format that applies to this title: its per-title override when the sidecar exists
        // and still matches the current series ID, else the global setting. (Specials detection stays on
        // the global Special Format and keywords, as the Naming Overrides dialog's warning says.)
        private string GetEffectiveSeasonFormat()
        {
            string season = Settings.Default.SeasonNameFormat ?? string.Empty;

            Models.TitleOverrides? overrides = TitleOverridesStore.Load(FolderPath!);
            if (overrides != null && TitleOverridesStore.Evaluate(overrides, string.IsNullOrEmpty(ID) ? PeekSavedId() : ID) == TitleOverridesStore.Status.Active)
            {
                season = TitleOverridesStore.Clean(overrides.SeasonNameFormat) ?? season;
            }

            return season;
        }

        public void LoadUnsortedEpisodes(Season unsortedSeason)
        {
            UnsortedEpisodeCollection = [];
            foreach (FileInfo file in EpisodeFiles())
            {
                UnsortedEpisodeCollection.Add(new Episode(file.FullName, file.Name, unsortedSeason));
            }
        }

        // The files directly in the show's folder that are of a type the user allows as video.
        private IEnumerable<FileInfo> EpisodeFiles()
        {
            string[] allowedFileTypes = AllowedFileTypes.Parse(Settings.Default.AllowedFileTypes);
            return new DirectoryInfo(FolderPath!).GetFiles().Where(file => AllowedFileTypes.Contains(allowedFileTypes, file.Extension));
        }

        /// <summary>Re-checks where a person's picture is: the one given, or all the actors when none is.</summary>
        public void LoadActorsThumb(Person? person) => RefreshThumbs(person, ActorCollection);

        public void LoadGuestsThumb(Person? person) => RefreshThumbs(person, GuestCollection);

        public void LoadCrewThumb(Person? person) => RefreshThumbs(person, CrewCollection);

        // With a person, just that one; without, everyone in the group. A group that does not exist yet has nothing to refresh.
        private static void RefreshThumbs(Person? person, ObservableCollection<Person>? group)
        {
            if (person == null && group == null)
            {
                return;
            }

            IEnumerable<Person> targets = person == null ? group! : [person];
            foreach (Person each in targets)
            {
                each.RefreshThumbPath();
            }
        }
    }
}
