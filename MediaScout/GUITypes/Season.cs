using System;
using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using MediaScout.Enums;
using MediaScout.Extensions;
using MediaScout.Helpers;
using MediaScout.Models.NFO;

namespace MediaScout.GUITypes
{
    public class Season : ObservableObject
    {
        // List rows are these objects; UI automation and screen readers announce a row by ToString(), which would otherwise be the type name.
        public override string ToString() => Name ?? string.Empty;

        #region Properties

        private int _episodeCount;
        private string? _episodeCountLabel;
        private long _totalFileSizeBytes;
        private string? _totalFileSize;
        private string? _totalFileSizeTooltip;

        public bool IsDeleted { get; set; }

        public string? MetadataFolderPath;

        public TVShow? TVShow
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(TVShow));
            }
        }

        public string? Name
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(Name));
            }
        }

        public string? FolderPath
        {
            get;
            set
            {
                field = value;
                MetadataFolderPath = Path.Combine(field!, "metadata");
                OnPropertyChanged(nameof(FolderPath));
            }
        }

        public bool IsUnsortedEpisodeCollection
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(IsUnsortedEpisodeCollection));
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

        public ObservableCollection<Episode>? EpisodeCollection
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(EpisodeCollection));
            }
        }

        // Read-only, derived aggregates over EpisodeCollection - see RefreshEpisodeAggregates().
        // EpisodeCount/EpisodeCountLabel are cheap (just EpisodeCollection.Count) and kept live via
        // the CollectionChanged subscription in LoadEpisodes(); TotalFileSizeBytes/TotalFileSize/
        // TotalFileSizeTooltip additionally require re-Load()ing every episode's sidecar file, so
        // they're only refreshed explicitly (on season-open, or the same CollectionChanged event).
        public int EpisodeCount
        {
            get { return _episodeCount; }
            set { _episodeCount = value; OnPropertyChanged("EpisodeCount"); }
        }

        public string? EpisodeCountLabel
        {
            get { return _episodeCountLabel; }
            set { _episodeCountLabel = value; OnPropertyChanged("EpisodeCountLabel"); }
        }

        public long TotalFileSizeBytes
        {
            get { return _totalFileSizeBytes; }
            set { _totalFileSizeBytes = value; OnPropertyChanged("TotalFileSizeBytes"); }
        }

        public string? TotalFileSize
        {
            get { return _totalFileSize; }
            set { _totalFileSize = value; OnPropertyChanged("TotalFileSize"); }
        }

        public string? TotalFileSizeTooltip
        {
            get { return _totalFileSizeTooltip; }
            set { _totalFileSizeTooltip = value; OnPropertyChanged("TotalFileSizeTooltip"); }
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

        #endregion

        public Season(string folderPath, string name, TVShow tvShow, bool isUnsortedEpisodeCollection)
        {
            (IsUnsortedEpisodeCollection, TVShow, FolderPath, Name) = (isUnsortedEpisodeCollection, tvShow, folderPath, name);

            LoadEpisodes();
            LoadSeasonText();
        }

        private void LoadEpisodes()
        {
            EpisodeCollection = [];

            string[] allowedFiles = AllowedFileTypes.Parse(MediaScout.Properties.Settings.Default.AllowedFileTypes);

            // Captured once and reused for TilePosterPath below, rather than issuing a second
            // directory listing / File.Exists just to find folder.jpg.
            FileInfo[] files = new DirectoryInfo(FolderPath!).GetFiles();

            foreach (FileInfo fileInfo in files.Where(f => AllowedFileTypes.Contains(allowedFiles, f.Extension)))
            {
                EpisodeCollection.Add(new Episode(fileInfo.FullName, fileInfo.Name, this));
            }

            TilePosterPath = ResolveTilePosterPath(files);

            EpisodeCount = EpisodeCollection.Count;
            EpisodeCountLabel = StreamDetailsDisplayHelper.GetEpisodeCountLabel(EpisodeCount);

            // Subscribed after the initial build (not before), so populating EpisodeCollection above
            // doesn't itself trigger RefreshEpisodeAggregates()'s per-episode Load() pass once per
            // Add() call for every season of a show that hasn't even been opened yet.
            EpisodeCollection.CollectionChanged += (s, e) => RefreshEpisodeAggregates();
        }

        // The expensive half of the season-level aggregates: re-Load()s every episode's sidecar file
        // to get an up-to-date FileSizeBytes, so this must only run when the season's Episode panel is
        // actually being shown (see MainWindow.xaml.cs's OpenEpisodes()), not eagerly for every
        // season when a show loads. Re-Load()ing unconditionally (not just for never-loaded episodes)
        // also means the total picks up freshly-probed sizes after a "Process All Episodes" run, which
        // writes fresh sidecar files to disk but doesn't refresh the live Episode.FileSizeBytes in memory.
        public void RefreshEpisodeAggregates()
        {
            EpisodeCount = EpisodeCollection!.Count;
            EpisodeCountLabel = StreamDetailsDisplayHelper.GetEpisodeCountLabel(EpisodeCount);

            long total = 0;
            foreach (Episode episode in EpisodeCollection!)
            {
                episode.Load();
                total += episode.FileSizeBytes;
            }

            TotalFileSizeBytes = total;
            TotalFileSize = StreamDetailsDisplayHelper.GetFileSizeLabel(total);
            TotalFileSizeTooltip = StreamDetailsDisplayHelper.GetTotalFileSizeTooltip(total);
        }

        // Pure - no side effects (unlike ResolveImagePath, which also assigns Poster/Backdrop/Banner
        // for the currently-selected season's detail-pane display).
        private static string? ResolveTilePosterPath(FileInfo[] files)
        {
            foreach (FileInfo fileInfo in files)
            {
                if (String.Equals(fileInfo.Name, "folder.jpg", StringComparison.OrdinalIgnoreCase))
                {
                    return fileInfo.FullName;
                }
            }

            return null;
        }

        // For refreshing after the initial load (e.g. once push invalidation notifies that a scan
        // wrote a new season poster) - unlike LoadEpisodes(), there's no already-materialized file
        // list to reuse here, so this does its own single File.Exists check.
        public void RefreshTilePosterPath()
        {
            string filePath = Path.Combine(FolderPath!, "folder.jpg");
            TilePosterPath = File.Exists(filePath) ? filePath : null;
        }

        // Returns a file path, not a decoded image - ImageUserControl.SourcePath loads and decodes
        // it asynchronously. Preserves the on-disk probe order and the Poster/Backdrop/Banner
        // side-effect assignment the old GetImage(TVShowPosterType) had, minus the synchronous decode.
        //
        // Like TVShow.ResolveImagePath, deliberately does NOT require the file to exist yet: pointing
        // SourcePath at the eventual destination (ImageUserControl shows its placeholder until the
        // file appears) is what lets its per-file live-reload (ImageFileChangedMessage) pick the
        // image up the moment Process/Fetch downloads it, instead of only after the season is
        // reselected. The backdrop falls back to fanart.jpg, which Process saves unconditionally
        // (backdrop.jpg is an extra MyMovies-only copy), and an existing file of either name wins.
        public string? ResolveImagePath(TVShowPosterType tvShowPosterType)
        {
            // Each arm stores the path it resolved as well as returning it. The backdrop is found unconditionally,
            // whatever the save settings are - see TVShow.Load()'s equivalent comment.
            return tvShowPosterType switch
            {
                TVShowPosterType.SeasonPoster => Poster = Path.Combine(FolderPath!, "folder.jpg"),
                TVShowPosterType.SeasonBackdrop => Backdrop = FileSystemHelper.FindExistingBackdrop(FolderPath!, Properties.Settings.Default.SaveMyMoviesMeta, Properties.Settings.Default.SaveXBMCMeta)
                    ?? Path.Combine(FolderPath!, "fanart.jpg"),
                TVShowPosterType.SeasonBanner => Banner = Path.Combine(FolderPath!, "banner.jpg"),
                _ => null,
            };
        }

        // XAML-bindable "Season N" using the unpadded number from GetNumber() (e.g. "Season 03" on
        // disk reads as "Season 3" here) - Specials (GetNumber()==0) and Unsorted Episodes
        // (GetNumber()==-1, no digits in the name at all) have no meaningful number to substitute in,
        // so those fall back to the raw folder Name unchanged.
        public string? DisplayName => GetNumber() > 0 ? $"Season {GetNumber()}" : Name;

        // The season's own title/overview, kept apart from the folder-derived Name/DisplayName that
        // GetNumber(), RebuildSeason and Strip all depend on. Both are null for a season TVDB never
        // titled or one processed before this existed, and every consumer falls back to the folder name.
        private string? _title;
        private string? _overview;

        public string? Title
        {
            get { return _title; }
            private set
            {
                _title = value;
                OnPropertyChanged("Title");
                OnPropertyChanged("HeadingText");
                OnPropertyChanged("BreadcrumbText");
                OnPropertyChanged("TileText");
            }
        }

        public string? Overview
        {
            get { return _overview; }
            private set
            {
                _overview = value;
                OnPropertyChanged("Overview");
                OnPropertyChanged("HasOverview");
            }
        }

        public bool HasOverview => !String.IsNullOrWhiteSpace(Overview);

        // "Season 2: Spook Street" when titled, otherwise exactly what the panel showed before (Name).
        public string? HeadingText => String.IsNullOrWhiteSpace(Title) ? Name : $"{DisplayName}: {Title}";

        // Same, for the Episodes breadcrumb, whose untitled form has always been DisplayName
        // ("Season 3", unpadded) rather than the raw folder name.
        public string? BreadcrumbText => String.IsNullOrWhiteSpace(Title) ? DisplayName : $"{DisplayName}: {Title}";

        // Gallery tiles are narrow, so just the title when there is one.
        public string? TileText => String.IsNullOrWhiteSpace(Title) ? Name : Title;

        // season.nfo (Emby/Jellyfin shape, written by TVScout) wins; otherwise the show's own
        // <namedseason> entry (Kodi shape) supplies the title. Both are plain file reads of data that
        // is already on disk, with no TVDB call, so they work offline and for hand-edited files.
        public void LoadSeasonText()
        {
            if (IsUnsortedEpisodeCollection || String.IsNullOrEmpty(FolderPath))
            {
                Title = null;
                Overview = null;
                return;
            }

            SeasonNFO? seasonNFO = SeasonNFO.TryLoad(TVShowXMLExtensions.GetSeasonNFOFilePath(FolderPath));
            string? title = seasonNFO?.Title;

            if (String.IsNullOrWhiteSpace(title))
            {
                int number = GetNumber();
                title = TVShow?.TVShowNFO?.NamedSeasons?.FirstOrDefault(n => n.Number == number)?.Name;
            }

            Title = String.IsNullOrWhiteSpace(title) ? null : title.Trim();
            Overview = String.IsNullOrWhiteSpace(seasonNFO?.Plot) ? null : seasonNFO.Plot.Trim();
        }

        public int GetNumber()
        {
            Properties.Settings settings = Properties.Settings.Default;
            int padding = int.TryParse(settings.SeasonFolderNumZeroPadding, out int parsedPadding) ? parsedPadding : 0;
            return FileSystemHelper.GetSeasonNumber(Name!, settings.SeasonFolderName, settings.SpecialsFolderName, settings.SpecialNameFormat, padding);
        }

        // Display order: Unsorted Episodes first, then seasons by number, Specials (0) last. Names break ties.
        public static readonly IComparer<Season> DisplayOrder = Comparer<Season>.Create((a, b) =>
        {
            int byKey = a.DisplayOrderKey().CompareTo(b.DisplayOrderKey());
            return byKey != 0 ? byKey : StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name);
        });

        // Inserts a season where DisplayOrder puts it (after any equal ones), instead of appending.
        public static void InsertInOrder(IList<Season> seasons, Season added)
        {
            int index = 0;
            while (index < seasons.Count && DisplayOrder.Compare(seasons[index], added) <= 0)
            {
                index++;
            }

            seasons.Insert(index, added);
        }

        private int DisplayOrderKey()
        {
            if (IsUnsortedEpisodeCollection)
            {
                return int.MinValue;
            }

            int number = GetNumber();
            return number == 0 ? int.MaxValue : number;
        }
    }
}
