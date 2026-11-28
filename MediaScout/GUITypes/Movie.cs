using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MediaScout.Enums;
using MediaScout.Helpers;
using MediaScout.Models.NFO;
using MediaScout.Models.XML;

namespace MediaScout.GUITypes
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class Movie : VideoDetailsDisplay
    {
        // List rows are these objects; UI automation and screen readers announce a row by ToString(), which would otherwise be the type name.
        public override string ToString() => Name ?? string.Empty;

        private TitleOverridesStore.Status _overrideStatus = TitleOverridesStore.Status.None;
        private string? _searchTerm = null;

        public Movie(string folderPath, string folderName, bool isUnsortedFileCollection)
        {
            (IsUnsortedFileCollection, FolderPath, Name, FolderName) = (isUnsortedFileCollection, folderPath, folderName, folderName);

            LoadFiles();
            GetYearFromFolder();

            MetadataChanged = false;
        }

        public Movie(string folderPath, string name, FileInfo fileInfo)
        {
            (IsUnsortedFileCollection, FolderPath, Name, FolderName) = (true, folderPath, name, name);

            // A loose file's own name is the best guide to its year; the folder only when that has none.
            MovieFileCollection = [];
            MovieFile movieFile = new(fileInfo.FullName, fileInfo.Name, this);
            if ((Year = movieFile.GetYearFromFileName()) == null)
            {
                GetYearFromFolder();
            }

            MovieFileCollection.Add(movieFile);
        }

        public bool IsDeleted { get; set; }

        public bool IsUnsortedFileCollection
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged("IsUnsortedFile");
            }
        }

        // The two metadata formats are kept side by side. Loading either one copies what it says into the movie.
        public MovieXML MovieXML
        {
            get;
            set
            {
                field = value;
                Adopt(value.ID, value.Title, value.Overview, value.Year, value.Rating);
                if (value.Genres != null)
                {
                    GenreCollection = [with(value.Genres)];
                }

                if (value.Studios != null)
                {
                    StudioCollection = [with(value.Studios)];
                }

                if (value.Persons is { Count: > 0 })
                {
                    ObservableCollection<Person> actors = [];
                    ObservableCollection<Person> crew = [];
                    (ActorCollection, CrewCollection) = (actors, crew);
                    foreach (PersonXML personXML in ListHelper.DistinctByPerson(value.Persons))
                    {
                        Person person = new(personXML.Name, personXML.Type, personXML.Role, this);
                        ObservableCollection<Person> group = personXML.Type switch
                        {
                            "Actor" => actors,
                            "Crew" => crew,
                            _ => throw new Exception("Unhandled person type"),
                        };
                        group.Add(person);
                    }
                }

                SetStreamDetailsDisplay(value.StreamDetails);
                RefreshExternalSubtitlesDisplay();
                OnPropertyChanged(nameof(MovieXML));
            }
        } = new();

        public MovieNFO MovieNFO
        {
            get;
            set
            {
                field = value;
                Adopt(value.ID, value.Title, value.Plot, value.Year, value.Rating);
                GenreCollection = [with(ListHelper.BuildGenreArrayFromString(value.Genre))];
                StudioCollection = [with(ListHelper.BuildStudioArrayFromString(value.Studio))];
                if (value.Actors is { Count: > 0 })
                {
                    ActorCollection = [.. value.Actors.Select(actor => new Person(actor.Name, "Actor", actor.Role, this))];
                }

                SetStreamDetailsDisplay(value.FileInfo);
                RefreshExternalSubtitlesDisplay();
                OnPropertyChanged(nameof(MovieNFO));
            }
        } = new();

        // Taking values from a loaded file goes through the same properties as an edit, so they reach both formats.
        private void Adopt(string? id, string? title, string? description, string? year, string? rating)
        {
            (ID, Name, Description, Year) = (id, title, description, year);
            if (!string.IsNullOrEmpty(rating))
            {
                Rating = decimal.Parse(rating);
            }
        }

        // ID/Name/Description/Year/Rating/Runtime/GenreCollection/StudioCollection all cascade into
        // BOTH MovieXML and MovieNFO unconditionally, regardless of SaveMyMoviesMeta/SaveXBMCMeta -
        // those settings only gate what actually gets WRITTEN to disk (SaveMovie()/MovieScout), not
        // which in-memory representation stays in sync. Without this, editing a field (or loading it
        // from whichever format was actually on disk) while one format's setting was off left that
        // format's in-memory object stale, so flipping the setting on later and hitting Save could
        // write near-empty content for it.
        public string? ID
        {
            get;
            set
            {
                field = value;
                (MovieXML.ID, MovieNFO.ID) = (value, value);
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

        // The ID stored in mymovies.xml, else movie.nfo - the same order Load() uses - without touching any property or
        // showing the "failed to load" message a corrupt file would give Load().
        private string? PeekSavedId() =>
            MetadataFileHelper.PeekSavedId<MovieXML, MovieNFO>(XMLFile, NFOFile, xml => xml.ID, nfo => nfo.ID);

        public string? Name
        {
            get;
            set
            {
                _searchTerm = field = value;
                (MovieXML.Title, MovieNFO.Title) = (value, value);
                MarkChanged();
                OnPropertyChanged(nameof(Name));
            }
        }

        public string? Description
        {
            get;
            set
            {
                field = value;
                (MovieXML.Overview, MovieNFO.Plot) = (value, value);
                MarkChanged();
                OnPropertyChanged(nameof(Description));
            }
        }

        public string? Year
        {
            get;
            set
            {
                field = value;
                (MovieXML.Year, MovieNFO.Year) = (value, value);
                MarkChanged();
                OnPropertyChanged(nameof(Year));
            }
        }

        public decimal Rating
        {
            get;
            set
            {
                field = value;
                (MovieXML.Rating, MovieNFO.Rating) = (value.ToString(), value.ToString());
                MarkChanged();
                OnPropertyChanged(nameof(Rating));
            }
        }

        public string? Runtime
        {
            get;
            set
            {
                field = value;
                (MovieXML.RunTime, MovieNFO.RunTime) = (value, value);
                MarkChanged();
                OnPropertyChanged(nameof(Runtime));
            }
        }

        // Read-only, derived values probed directly from the video file (see VideoTechInfoHelper) -
        // populated by SetStreamDetailsDisplay from whichever of MovieXML.StreamDetails/
        // MovieNFO.FileInfo was actually loaded, not user-editable, so no MetadataChanged side
        // effect unlike the properties above. "Duration" (not "Runtime" - already taken above by the
        // pre-existing TMDB-minutes field) shows the probed hh:mm:ss value for the Movie File panel.
        // A second, visually distinct chip from the embedded-track "Subtitles" one above, reflecting
        // downloaded/hand-placed external subtitle sidecar files instead of ffprobe-detected tracks
        // muxed into the video itself. Keyed off the movie's first video file (the common case is
        // exactly one file per movie folder) - called from the MovieXML/MovieNFO setters above and
        // the MovieFileCollection setter below, since either can become available first depending on
        // load order; recomputing is just a cheap local directory scan, so calling it from all three
        // is simpler than tracking which one ran last. Public so MainWindow can also call it directly
        // in response to a SubtitleFileChangedMessage - a manual "Change Subtitle..."/delete doesn't
        // otherwise touch MovieXML/MovieNFO/MovieFileCollection, so the chip would stay stale until
        // the next Reload without this.
        public void RefreshExternalSubtitlesDisplay() => SetExternalSubtitlesDisplay(MovieFileCollection?.FirstOrDefault()?.FilePath);

        // A title is listed before its metadata is loaded (that happens when it is selected), so searching by genre reads the
        // genres from its metadata files, once, instead of waiting for it to be selected.
        private IReadOnlyList<string>? _genresOnDisk;

        /// <summary>The names of the title's genres: those already loaded, else the ones saved in its metadata files.</summary>
        public IEnumerable<string?> GenreNames => GenreCollection is { Count: > 0 }
            ? GenreCollection.Select(genre => genre.Name)
            : _genresOnDisk ??= MetadataFileHelper.PeekGenres<MovieXML, MovieNFO>(XMLFile, NFOFile,
                xml => xml.Genres.Select(genre => genre.Name),
                nfo => ListHelper.BuildGenreArrayFromString(nfo.Genre).Select(genre => genre.Name));

        public ObservableCollection<GenreXML>? GenreCollection
        {
            get;
            set
            {
                field = value;
                _genresOnDisk = null;
                MovieXML.Genres = ListHelper.BuildGenreListFromGenreEnumerable(value);
                MovieNFO.Genre = ListHelper.BuildStringFromGenreEnumerable(value);
                MarkChanged();
                OnPropertyChanged(nameof(GenreCollection));
            }
        }

        public ObservableCollection<StudioXML>? StudioCollection
        {
            get;
            set
            {
                field = value;
                MovieXML.Studios = ListHelper.BuildStudioListFromStudioEnumerable(value);
                MovieNFO.Studio = ListHelper.BuildStringFromStudioEnumerable(value);
                MarkChanged();
                OnPropertyChanged(nameof(StudioCollection));
            }
        }

        public string? XMLFile { get; set; }

        public string? NFOFile { get; set; }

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
                XMLFile = Path.Combine(value!, "mymovies.xml");
                NFOFile = Path.Combine(value!, "movie.nfo");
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

        /// <summary>What a metadata search looks for; the name until it is first asked for (see GetSearchTerm).</summary>
        public string? SearchTerm
        {
            get => _searchTerm;
            set => SetProperty(ref _searchTerm, value);
        }

        public ObservableCollection<MovieFile>? MovieFileCollection
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(MovieFileCollection));
                RefreshExternalSubtitlesDisplay();
            }
        }

        public ObservableCollection<Person>? ActorCollection
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(ActorCollection));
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

        #region Image Members

        // Returns a file path, not a decoded image - ImageUserControl.SourcePath loads and decodes
        // it asynchronously. Preserves the on-disk probe order and the Poster/Backdrop side-effect
        // assignment the old GetImage(MoviePosterType) had, minus the synchronous decode.
        //
        // Deliberately does NOT require the file to already exist for Poster, or for whichever
        // Backdrop destination is enabled in Settings: SourcePath being set to the eventual
        // destination (even before it exists) is what lets ImageUserControl's per-file live-reload
        // (ImageFileChangedMessage, fired once ImageDownloadHelper actually saves that exact path)
        // pick the image up as soon as Process/Fetch downloads it, instead of only appearing after
        // a full reselect. ImageUserControl already renders a placeholder for a SourcePath whose
        // file doesn't exist yet, so this has no visual effect until the file actually appears.
        public string? ResolveImagePath(MoviePosterType moviePosterType) => moviePosterType switch
        {
            MoviePosterType.Poster => Poster = Path.Combine(FolderPath!, "folder.jpg"),
            MoviePosterType.Backdrop => ResolveBackdropPath(),
            _ => null,
        };

        // An existing backdrop wins, and detecting it is unconditional - see Movie.Load()'s equivalent comment. Without one, the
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

        #endregion

        #region Load Properties

        // Detecting previously-collected metadata on disk is deliberately unconditional - the
        // SaveMyMoviesMeta/SaveXBMCMeta settings only control what gets WRITTEN going forward
        // (Process/Fetch/Save), not whether the app can see metadata a prior run already saved.
        // When both formats are on disk the one written last wins, so a leftover from a format
        // that has since been switched off cannot hide a re-match saved in the current one.
        public void Load()
        {
            // The newer file is read first; the other one as well when that gave nothing, or no match ID.
            bool nfoFirst = MetadataFileHelper.NfoIsNewer(XMLFile, NFOFile);
            Func<bool> first = nfoFirst ? LoadFromNFO : LoadFromXML;
            Func<bool> second = nfoFirst ? LoadFromXML : LoadFromNFO;

            bool loaded = first();
            if (!loaded || ID == null)
            {
                loaded = second() || loaded;
            }

            SyncActorsBetweenFormats();

            foreach (ObservableCollection<Person>? people in new[] { ActorCollection, CrewCollection })
            {
                RefreshThumbs(null, people);
            }

            // What was just read is what is saved, so a successful load leaves nothing to save.
            MetadataChanged &= !loaded;
        }

        // Only the format found on disk fills the actor lists (the setters build the collections from it), so with just
        // one of mymovies.xml / movie.nfo present the other model has no actors, and saving with that format on would
        // write it without any. Copies the actors across when the other side has none; never overwrites a list that
        // has entries, and leaves the collections alone (they already show what was loaded). The NFO has no crew.
        private void SyncActorsBetweenFormats()
        {
            if (MovieNFO.Actors.Count == 0 && MovieXML.Persons.Count != 0)
            {
                foreach (PersonXML person in MovieXML.Persons.Where(p => p.Type == "Actor"))
                {
                    MovieNFO.Actors.Add(new PersonNFO { Name = person.Name, Role = person.Role, Thumb = person.Thumb });
                }
            }
            else if (MovieXML.Persons.Count == 0 && MovieNFO.Actors.Count != 0)
            {
                foreach (PersonNFO actor in MovieNFO.Actors)
                {
                    MovieXML.Persons.Add(new PersonXML { Name = actor.Name, Type = "Actor", Role = actor.Role, Thumb = actor.Thumb });
                }
            }
        }

        public bool LoadFromXML() => LoadMetadataFile<MovieXML>(XMLFile, xml => MovieXML = xml);

        public bool LoadFromNFO() => LoadMetadataFile<MovieNFO>(NFOFile, nfo => MovieNFO = nfo);

        #endregion

        #region Get Search Term And Year Properties

        public string? GetSearchTerm(string? searchTerm) => SearchTermHelper.GetSearchTerm(searchTerm);

        /// <summary>The search term: the name until it is first asked for, then the name with its noise (year, quality tags) removed.</summary>
        public string? GetSearchTerm() => SearchTerm == Name ? SearchTerm = GetSearchTerm(Name) : SearchTerm;

        /// <summary>The last four-digit number in the folder name, unless the year is already known.</summary>
        public string? GetYearFromFolder()
        {
            string? known = Year;
            if (known != null)
            {
                return known;
            }

            MatchCollection fourDigitNumbers = Regex.Matches(ProviderIdTags.Strip(Name!), @"\d{4}"); // an ID tag's digits are not a year
            return fourDigitNumbers.Count > 0 ? Year = fourDigitNumbers[^1].Value : null;
        }

        /// <summary>The year from the saved metadata, else from the folder name.</summary>
        public string? GetYear()
        {
            Load();
            return GetYearFromFolder();
        }

        #endregion

        #region Load Actors Thumb

        /// <summary>Re-checks where a person's picture is: the one given, or all the actors when none is.</summary>
        public void LoadActorsThumb(Person? person) => RefreshThumbs(person, ActorCollection);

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

        #endregion

        public void LoadFiles()
        {
            string[] allowedFileTypes = AllowedFileTypes.Parse(Properties.Settings.Default.AllowedFileTypes);
            MovieFileCollection = [];
            foreach (FileInfo file in new DirectoryInfo(FolderPath!).GetFiles().Where(f => AllowedFileTypes.Contains(allowedFileTypes, f.Extension)))
            {
                MovieFileCollection.Add(new MovieFile(file.FullName, file.Name, this));
            }
        }

        private string DebuggerDisplay => $"{Name}";
    }
}
