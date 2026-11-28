using System;
using CommunityToolkit.Mvvm.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using MediaScout.Enums;
using MediaScout.MetadataService.OpenSubtitles.Hashing;

namespace MediaScout.GUITypes
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class MovieFile : ObservableObject
    {
        // List rows are these objects; UI automation and screen readers announce a row by ToString(), which would otherwise be the type name.
        public override string ToString() => Name ?? string.Empty;

        private string? _subtitleHash = null;
        private bool _subtitleHashComputeStarted = false;

        public MovieFile(string filePath, string name, Movie movie)
        {
            (FilePath, Movie, Name) = (filePath, movie, name);

            RefreshTilePosterPath();
        }

        public bool IsDeleted { get; set; }

        public Movie? Movie
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(Movie));
            }
        }

        public string? StrippedFileName = null;

        public string? Name
        {
            get;
            set
            {
                field = value;
                StrippedFileName = Path.GetFileNameWithoutExtension(field);
                OnPropertyChanged(nameof(Name));
            }
        }

        public string? FilePath
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(FilePath));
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

        // A local file path, not a decoded image - the gallery tile DataTemplate's ImageUserControl
        // binds this via SourcePath. See ResolveTilePosterPath/RefreshTilePosterPath below.
        public string? TilePosterPath
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(TilePosterPath));
            }
        }

        // The same OpenSubtitles "moviehash" value MovieScout/the "Change Subtitle..." search sends
        // when looking up subtitles for this file - exposed here purely as a diagnostic aid (Details
        // view's hidden-by-default "Subtitle Hash" column) so a user can manually verify why a
        // download did or didn't come back flagged as "Matches File", e.g. by pasting it into
        // opensubtitles.org's own hash search. Deliberately NOT computed in the constructor: Movie
        // (and therefore every MovieFile under it) is constructed for the whole library on every
        // folder scan, and hashing reads 128KB off disk per file - fine for the handful of files a
        // single open movie has, but not something every file in a large library should pay for on
        // every scan just because the column exists. EnsureSubtitleHashComputedAsync is instead
        // called lazily from MovieFilePanel's DataGrid LoadingRow, so only rows actually realized in
        // the (Details-view-only) grid ever trigger a read.
        public string? SubtitleHash
        {
            get { return _subtitleHash; }
            private set { _subtitleHash = value; OnPropertyChanged("SubtitleHash"); }
        }

        public async Task EnsureSubtitleHashComputedAsync()
        {
            if (_subtitleHashComputeStarted)
            {
                return;
            }
            _subtitleHashComputeStarted = true;

            try
            {
                SubtitleHash = await OpenSubtitlesHasher.ComputeHashAsync(FilePath!);
            }
            catch (Exception)
            {
                SubtitleHash = null;
            }
        }

        #region Image Members

        // Returns a file path, not a decoded image - ImageUserControl.SourcePath loads and decodes
        // it asynchronously. Preserves the on-disk probe order and the Poster/Backdrop side-effect
        // assignment the old GetImage(MoviePosterType) had, minus the synchronous decode.
        public string? ResolveImagePath(MoviePosterType moviePosterType)
        {
            // Detection is unconditional - see Movie.Load()'s equivalent comment. The picture only counts when it exists.
            string? path = moviePosterType switch
            {
                MoviePosterType.FilePoster => Path.Combine(Movie!.FolderPath!, $"{StrippedFileName}.tbn"),
                MoviePosterType.FileBackdrop => Path.Combine(Movie!.FolderPath!, $"{StrippedFileName}_fanart.jpg"),
                _ => null,
            };

            if (path == null || !File.Exists(path))
            {
                return null;
            }

            if (moviePosterType == MoviePosterType.FilePoster)
            {
                Poster = path;
            }
            else
            {
                Backdrop = path;
            }

            return path;
        }

        // Pure - no Poster/Backdrop side-effect assignment, unlike ResolveImagePath (which is only
        // ever called for the single currently-selected movie file's detail-pane display).
        public string? ResolveTilePosterPath()
        {
            string path = Path.Combine(Movie!.FolderPath!, $"{StrippedFileName}.tbn");
            return File.Exists(path) ? path : null;
        }

        public void RefreshTilePosterPath()
        {
            TilePosterPath = ResolveTilePosterPath();
        }

        #endregion

        #region Get Search Term And Year Properties

        public string? GetSearchTerm()
        {
            return Movie!.GetSearchTerm(StrippedFileName);
        }

        public string? GetYearFromFileName()
        {
            // The last four-digit number in the name.
            MatchCollection fourDigitNumbers = Regex.Matches(Helpers.ProviderIdTags.Strip(Name!), @"\d{4}"); // an ID tag's digits are not a year
            return fourDigitNumbers.Count > 0 ? fourDigitNumbers[^1].Value : null;
        }

        public string? GetYearFromFolder()
        {
            return Movie!.GetYearFromFolder();
        }

        public string? GetYear()
        {
            Movie!.Load();

            if (Movie.Year == null)
            {
                GetYearFromFolder();
                if (Movie.Year == null)
                {
                    GetYearFromFileName();
                }
            }

            return Movie.Year;
        }

        #endregion

        private string DebuggerDisplay => $"{Name}";
    }
}
