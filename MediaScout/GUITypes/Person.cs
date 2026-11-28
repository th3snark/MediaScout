using CommunityToolkit.Mvvm.ComponentModel;
using System.IO;
using MediaScout.Helpers;

namespace MediaScout.GUITypes
{
    public class Person : ObservableObject
    {
        // List rows are these objects; UI automation and screen readers announce a row by ToString(), which would otherwise be the type name.
        public override string ToString() => Name ?? string.Empty;

        public Person(string? name, string? type, string? role, Movie movie)
        {
            // The owner is set before the name, because naming a person marks the owner's metadata as changed.
            IsMovieActor = true;
            Movie = movie;
            Describe(name, type, role, movie.FolderPath!);
        }

        public Person(string? name, string? type, string? role, TVShow tvShow)
        {
            IsMovieActor = false;
            TVShow = tvShow;
            Describe(name, type, role, tvShow.FolderPath!);
        }

        // Sets what the person is called and where their picture lives: under the movie or show's ".actors" folder for
        // XBMC, and under the images-by-name folder for MyMovies.
        private void Describe(string? name, string? type, string? role, string mediaFolderPath)
        {
            (Name, Type, Role) = (name, type, role);

            string? fileSafeName = FileSystemHelper.SanitizeFileNameComponent(Name);
            MyMoviesFolderPath = Path.Combine(Properties.Settings.Default.ImagesByNameLocation, fileSafeName ?? string.Empty);
            XBMCFolderPath = Path.Combine(mediaFolderPath, ".actors");
            XBMCFileName = $"{fileSafeName}.jpg";
        }

        public bool MetadataChanged
        {
            get;
            set
            {
                field = value;

                // Whoever owns this person is told too, so saving the owner picks the change up.
                if (!IsMovieActor)
                {
                    TVShow!.MetadataChanged = value;
                }
                else if (Movie != null)
                {
                    Movie.MetadataChanged = value;
                }

                OnPropertyChanged(nameof(MetadataChanged));
            }
        }

        public TVShow? TVShow
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(TVShow));
            }
        }

        public Movie? Movie
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(Movie));
            }
        }

        public string? Name
        {
            get;
            set
            {
                field = value;
                MetadataChanged = true;
                OnPropertyChanged(nameof(Name));
            }
        }

        public string? Type
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(Type));
            }
        }

        public string? Role
        {
            get;
            set
            {
                field = value;
                MetadataChanged = true;
                OnPropertyChanged(nameof(Role));
            }
        }

        // A local file path, not a decoded image - the dtActors DataTemplate's ImageUserControl
        // binds this via SourcePath, which loads and decodes it asynchronously (see
        // ResolveThumbPath/RefreshThumbPath below).
        public string? ThumbPath
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(ThumbPath));
            }
        }

        public string? MyMoviesFolderPath
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(MyMoviesFolderPath));
            }
        }

        public bool IsMovieActor
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(IsMovieActor));
            }
        }

        public string? XBMCFileName
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(XBMCFileName));
            }
        }

        public string? XBMCFolderPath
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(XBMCFolderPath));
            }
        }

        // Parameterless deliberately - XBMCFolderPath is already "<media folder>\.actors" (set in
        // both constructors below), so this needs no folder argument to combine with. The old
        // GetImage(string folderPath) took one and appended ".actors" itself, which meant the one
        // caller that passed XBMCFolderPath (MainWindow's RefreshActorThumb, and its ViewModel
        // duplicates) probed "...\.actors\.actors\Name.jpg" and always missed - that whole class of
        // caller confusion goes away with the parameter gone.
        // Deliberately does NOT require the file to already exist for whichever destination is
        // enabled in Settings: ThumbPath (bound to SourcePath via XAML) being set to the eventual
        // destination even before it exists is what lets ImageUserControl's per-file live-reload
        // (ImageFileChangedMessage, fired once ImageDownloadHelper actually saves that exact path)
        // pick the thumbnail up as soon as Process/Fetch downloads it, instead of only appearing
        // after a full reselect. ImageUserControl already renders a placeholder for a SourcePath
        // whose file doesn't exist yet, so this has no visual effect until the file actually appears.
        public string? ResolveThumbPath()
        {
            string myMoviesPath = Path.Combine(MyMoviesFolderPath!, "folder.jpg");
            if (File.Exists(myMoviesPath))
            {
                return myMoviesPath;
            }

            string xbmcPath = Path.Combine(XBMCFolderPath!, XBMCFileName!);
            if (File.Exists(xbmcPath))
            {
                return xbmcPath;
            }

            // Unlike Movie/TVShow's own poster/backdrop (which My Movies always saves directly
            // into the media folder), an actor/crew "My Movies" thumb only ever gets written when
            // ImagesByNameEnabled is also on - see MovieScout.cs/TVScout.cs's actor thumb saving,
            // gated on "SaveMyMoviesMeta && ImagesByNameEnabled". Falling back to myMoviesPath
            // without checking that second flag would point SourcePath at a file nothing ever
            // writes, silently defeating the live-reload fix above.
            if (Properties.Settings.Default.SaveMyMoviesMeta && Properties.Settings.Default.ImagesByNameEnabled)
            {
                return myMoviesPath;
            }

            if (Properties.Settings.Default.SaveXBMCMeta)
            {
                return xbmcPath;
            }

            return null;
        }

        public void RefreshThumbPath()
        {
            ThumbPath = ResolveThumbPath();
        }
    }
}
