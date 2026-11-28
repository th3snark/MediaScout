using System;
using System.IO;
using System.Threading.Tasks;
using MediaScout.Helpers;
using MediaScout.MetadataService.OpenSubtitles.Hashing;
using MediaScout.Models.NFO;
using MediaScout.Models.XML;

namespace MediaScout.GUITypes
{
    public class Episode : VideoDetailsDisplay
    {
        // List rows are these objects; UI automation and screen readers announce a row by ToString(), which would otherwise be the type name.
        public override string ToString() => Name ?? string.Empty;

        private string? _subtitleHash;
        private bool _subtitleHashComputeStarted;

        public Episode(string filePath, string name, Season season)
        {
            (FilePath, Season, EpisodeName, Name) = (filePath, season, name, name);
            MetadataChanged = false;

            RefreshTilePosterPath();
        }

        public bool IsDeleted { get; set; }
        public string? PosterFilename { get; set; }
        public string? StrippedFileName { get; set; }
        public string? XMLFile { get; set; }
        public string? NFOFile { get; set; }

        // The two metadata formats are kept side by side. Loading either one copies what it says into the episode.
        public EpisodeXML EpisodeXML
        {
            get;
            set
            {
                field = value;
                Adopt(value.ID, value.EpisodeName, value.Overview, value.FirstAired);
                PosterFilename = value.PosterName;
                RefreshTilePosterPath();

                SetStreamDetailsDisplay(value.StreamDetails);
                RefreshExternalSubtitlesDisplay();

                OnPropertyChanged(nameof(EpisodeXML));
            }
        } = new();

        public EpisodeNFO EpisodeNFO
        {
            get;
            set
            {
                field = value;
                Adopt(value.ID, value.Title, value.Plot, value.Aired);

                SetStreamDetailsDisplay(value.FileInfo);
                RefreshExternalSubtitlesDisplay();

                OnPropertyChanged(nameof(EpisodeNFO));
            }
        } = new();

        // Taking values from a loaded file goes through the same properties as an edit, so they reach both formats.
        private void Adopt(string? id, string? episodeName, string? description, string? airDate)
        {
            (ID, EpisodeName, Description, AirDate) = (id, episodeName, description, airDate);
        }

        // Read-only, derived values probed directly from the video file (see VideoTechInfoHelper) -
        // populated by SetStreamDetailsDisplay from whichever of EpisodeXML.StreamDetails/
        // EpisodeNFO.FileInfo was actually loaded, not user-editable, so no MetadataChanged side
        // effect unlike the properties above (mirrors GUITypes/Movie.cs's equivalent properties).
        // The same OpenSubtitles "moviehash" value TVScout/the "Change Subtitle..." search sends when
        // looking up subtitles for this episode - see MovieFile.SubtitleHash's matching comment for
        // why this is a diagnostic-only, hidden-by-default column and why it's deliberately NOT
        // computed eagerly. Season.RefreshEpisodeAggregates() already re-Load()s every episode in a
        // season from cheap sidecar XML, but that's not this - a moviehash read is 128KB straight off
        // the video file itself, which for a season's worth of episodes (or one read over a slow
        // network share) is real I/O this must not add to every season open. Computed lazily from
        // TVShowEpisodesPanel's DataGrid LoadingRow instead, same as MovieFile.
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

        // A second, visually distinct chip from the embedded-track "Subtitles" one above, reflecting
        // downloaded/hand-placed external subtitle sidecar files instead of ffprobe-detected tracks
        // muxed into the video itself. Unlike Movie.cs, Episode.FilePath is unambiguous (one file per
        // episode), so this needs no MovieFileCollection-style "first file" fallback - called from the
        // EpisodeXML/EpisodeNFO setters above and the FilePath setter below, since either can become
        // available first depending on load order. Public so MainWindow can also call it directly in
        // response to a SubtitleFileChangedMessage - see Movie.RefreshExternalSubtitlesDisplay's
        // matching comment.
        public void RefreshExternalSubtitlesDisplay() => SetExternalSubtitlesDisplay(FilePath);

        // ID/EpisodeName/AirDate/Description all cascade into BOTH EpisodeXML and EpisodeNFO
        // unconditionally, regardless of SaveMyMoviesMeta/SaveXBMCMeta - see Movie.cs's equivalent
        // comment on its ID setter for why.
        public string? ID
        {
            get;
            set
            {
                field = value;
                (EpisodeXML.ID, EpisodeNFO.ID) = (value, value);
                MetadataChanged = true;
                OnPropertyChanged(nameof(ID));
            }
        }

        public string? EpisodeName
        {
            get;
            set
            {
                field = value;
                (EpisodeXML.EpisodeName, EpisodeNFO.Title) = (value, value);
                MetadataChanged = true;
                OnPropertyChanged(nameof(EpisodeName));
                OnPropertyChanged(nameof(DisplayNumberLabel));
            }
        }

        // XAML-bindable "Episode n" prefix shown ahead of the editable title textbox, with a
        // trailing ": " only when EpisodeName is actually set (so an untitled episode doesn't show a
        // dangling colon). Number comes from the physical file name via
        // FileNameHelper.TryParseTVFileName - the same parse TVShowListViewModel already uses
        // elsewhere - rather than EpisodeXML.EpisodeNumber, which is metadata that may not exist yet
        // for a freshly-scanned, not-yet-fetched episode. Resolves to null entirely when the file
        // name has no parseable episode number, so the prefix just doesn't render.
        public string? DisplayNumberLabel
        {
            get
            {
                if (!FileNameHelper.TryParseTVFileName(StrippedFileName ?? "", out _, out int episodeNumber) || episodeNumber < 0)
                {
                    return null;
                }

                return String.IsNullOrEmpty(EpisodeName) ? $"Episode {episodeNumber}" : $"Episode {episodeNumber}: ";
            }
        }

        public string? AirDate
        {
            get;
            set
            {
                field = value;
                (EpisodeXML.FirstAired, EpisodeNFO.Aired) = (value, value);
                MetadataChanged = true;
                OnPropertyChanged(nameof(AirDate));
            }
        }

        public string? Description
        {
            get;
            set
            {
                field = value;
                (EpisodeXML.Overview, EpisodeNFO.Plot) = (value, value);
                MetadataChanged = true;
                OnPropertyChanged(nameof(Description));
            }
        }

        public string? Name
        {
            get;
            set
            {
                field = value;
                StrippedFileName = Path.GetFileNameWithoutExtension(field);
                XMLFile = Path.Combine(Season!.MetadataFolderPath!, String.Format("{0}.xml", StrippedFileName));
                NFOFile = Path.Combine(Season.FolderPath!, String.Format("{0}.nfo", StrippedFileName));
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
                RefreshExternalSubtitlesDisplay();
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

        // A local file path, not a decoded image - the gallery tile DataTemplate's ImageUserControl
        // binds this via SourcePath. See ResolveTilePosterPath/RefreshTilePosterPath below for why
        // this is a distinct, side-effect-free property from Poster/ResolveImagePath.
        public string? TilePosterPath
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(TilePosterPath));
            }
        }

        public Season? Season
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(Season));
            }
        }

        // Returns a file path, not a decoded image - ImageUserControl.SourcePath loads and decodes
        // it asynchronously. Preserves the on-disk probe order and the Poster/PosterFilename
        // side-effect assignment (including the XML metadata write) the old GetImage(string) had,
        // minus the synchronous decode. This is the single-selection detail-pane call site, invoked
        // once per user action - unlike a gallery tile resolver, it's fine for this to keep writing
        // to the episode's XML metadata file.
        // Detection (the two File.Exists probes) is unconditional - see Episode.Load()'s equivalent
        // comment - but UpdatePosterFileNameInXMLFile() actually writes episode.xml to disk, so that
        // one call stays gated on SaveMyMoviesMeta even though the probe/in-memory assignment above
        // it doesn't.
        public string? ResolveImagePath(string? posterFileName)
        {
            string? path = FindPoster(posterFileName, out bool namedInMetadata);
            if (path == null)
            {
                return null;
            }

            Poster = path;
            PosterFilename = namedInMetadata ? posterFileName : null;
            if (namedInMetadata && Properties.Settings.Default.SaveMyMoviesMeta)
            {
                UpdatePosterFileNameInXMLFile();
            }

            return path;
        }

        // Deliberately separate from ResolveImagePath: that method writes PosterFilename back to
        // the episode's XML metadata file as a side effect, which is fine for the single-selection
        // detail-pane call site but would fire one XML write per tile if reused here for a gallery
        // of possibly dozens of episodes. This is a pure read - it uses whatever PosterFilename is
        // already known (populated once metadata has been loaded, e.g. by a prior selection) rather
        // than triggering a fresh load, and never touches disk beyond a File.Exists check.
        public string? ResolveTilePosterPath() => FindPoster(PosterFilename, out _);

        // The poster the metadata names, in the season's metadata folder, or else "<episode>.tbn" beside the episode. Only a file
        // that exists counts.
        private string? FindPoster(string? posterFileName, out bool namedInMetadata)
        {
            namedInMetadata = !string.IsNullOrEmpty(posterFileName);
            if (namedInMetadata)
            {
                string named = Path.Combine(Season!.MetadataFolderPath!, posterFileName!);
                if (File.Exists(named))
                {
                    return named;
                }
            }

            namedInMetadata = false;
            string beside = Path.Combine(Season!.FolderPath!, $"{StrippedFileName}.tbn");
            return File.Exists(beside) ? beside : null;
        }

        public void RefreshTilePosterPath()
        {
            TilePosterPath = ResolveTilePosterPath();
        }

        public void UpdatePosterFileNameInXMLFile() => MetadataFileHelper.SetElementText(XMLFile, "FileName", PosterFilename);

        // Detecting previously-collected metadata on disk is deliberately unconditional - the
        // SaveMyMoviesMeta/SaveXBMCMeta settings only control what gets WRITTEN going forward
        // (Process/Fetch/Save), not whether the app can see metadata a prior run already saved.
        // When both formats are on disk the one written last wins, so a leftover from a format
        // that has since been switched off cannot hide a re-match saved in the current one.
        public void Load()
        {
            if (MetadataFileHelper.LoadNewestFirst(XMLFile, NFOFile, LoadFromXML, LoadFromNFO))
            {
                MetadataChanged = false;
            }
        }

        public bool LoadFromXML() => LoadMetadataFile<EpisodeXML>(XMLFile, xml => EpisodeXML = xml);

        public bool LoadFromNFO() => LoadMetadataFile<EpisodeNFO>(NFOFile, nfo => EpisodeNFO = nfo);
    }
}
