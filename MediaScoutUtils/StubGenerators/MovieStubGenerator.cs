using System;
using System.IO;
using System.Linq;
using MediaScout.Models.XML;

namespace MediaScoutUtils.StubGenerators
{
    // Stubs out a single Movie folder matching MediaScout's real on-disk convention (confirmed
    // against Movies\Inception (2010)\ on this machine): {Title} ({Year})\{Title} ({Year}).{ext},
    // plus an optional mymovies.xml sidecar (MovieXML) - Movie.FileSizeBytes reads
    // StreamDetails/SourceFileSizeBytes from that sidecar, not the video file's live length, so a
    // stub without metadata shows no Size chip in MediaScout until it's Processed for real.
    public static class MovieStubGenerator
    {
        // dummyFileName, when non-empty, names the video file itself (e.g. "foobar.avi") instead of
        // the real "{Title} ({Year}).{ext}" convention - the folder is still named/created from
        // title/year either way, since that's what MediaScout actually scans by.
        //
        // unsorted drops the video straight into libraryRoot instead of a "{Title} ({Year})" subfolder,
        // simulating a file that hasn't been organized/processed yet - metadata is always skipped in
        // this mode (regardless of includeMetadata) since mymovies.xml is a fixed filename and multiple
        // unsorted movies sharing libraryRoot would stomp on each other's sidecar.
        //
        // Whichever name would otherwise collide with something already on disk - the folder in sorted
        // mode, the video file itself in unsorted mode - gets a " 2", " 3", ... suffix, continuing past
        // any pre-existing numbered stubs rather than restarting from 1, so repeat runs (or a multi-count
        // create, see MainForm) never overwrite earlier ones.
        public static string Create(string libraryRoot, string title, string year, string extension, bool includeMetadata, string? dummyFileName, bool unsorted, IProgress<string> progress)
        {
            string folderName = GetFolderName(title, year);
            string movieFolderPath;
            string videoFileName;

            if (unsorted)
            {
                Directory.CreateDirectory(libraryRoot);
                string baseVideoFileName = string.IsNullOrWhiteSpace(dummyFileName) ? folderName : Sanitize(dummyFileName);
                videoFileName = GetUniqueName(baseVideoFileName, name => File.Exists(Path.Combine(libraryRoot, name + extension)));
                movieFolderPath = libraryRoot;
            }
            else
            {
                string uniqueFolderName = GetUniqueName(folderName, name => Directory.Exists(Path.Combine(libraryRoot, name)));
                movieFolderPath = Path.Combine(libraryRoot, uniqueFolderName);
                Directory.CreateDirectory(movieFolderPath);
                progress?.Report($"Created folder: {movieFolderPath}");
                videoFileName = string.IsNullOrWhiteSpace(dummyFileName) ? uniqueFolderName : Sanitize(dummyFileName);
            }

            string videoPath = Path.Combine(movieFolderPath, videoFileName + extension);
            long sizeBytes = HelperRoutines.CreateDummyMediaFile(videoPath);
            progress?.Report($"Created video: {Path.GetFileName(videoPath)}");

            if (includeMetadata && !unsorted)
            {
                MovieXML movieXML = new()
                {
                    OriginalTitle = title,
                    Year = year,
                    Overview = "Stress-test placeholder movie.",
                    StreamDetails = new StreamDetailsXML
                    {
                        SourceFileSizeBytes = sizeBytes,
                        VideoCodec = DummyVideoSpecs.VideoCodec,
                        Width = DummyVideoSpecs.Width,
                        Height = DummyVideoSpecs.Height,
                        AspectRatio = DummyVideoSpecs.AspectRatio,
                        DurationSeconds = DummyVideoSpecs.DurationSeconds,
                        AudioChannels = DummyVideoSpecs.AudioChannels
                    }
                };
                movieXML.SaveXML(movieFolderPath);
                progress?.Report($"Wrote metadata: {movieXML.GetXMLFileName()}");
            }

            return movieFolderPath;
        }

        // Only ever deletes the exact path/file it itself would create (never an arbitrary
        // caller-supplied path), as a basic safety rail for the form's Delete button. In unsorted mode
        // there's no per-movie folder to remove, so only the single video file is deleted.
        public static void Delete(string libraryRoot, string title, string year, string extension, string? dummyFileName, bool unsorted)
        {
            if (!unsorted)
            {
                string movieFolderPath = Path.Combine(libraryRoot, GetFolderName(title, year));
                if (Directory.Exists(movieFolderPath))
                {
                    Directory.Delete(movieFolderPath, recursive: true);
                }
                return;
            }

            string videoFileName = string.IsNullOrWhiteSpace(dummyFileName) ? GetFolderName(title, year) : Sanitize(dummyFileName);
            string videoPath = Path.Combine(libraryRoot, videoFileName + extension);
            if (File.Exists(videoPath))
            {
                File.Delete(videoPath);
            }
        }

        public static string GetFolderName(string title, string year)
        {
            string rawName = string.IsNullOrWhiteSpace(year) ? title : $"{title} ({year})";
            return Sanitize(rawName);
        }

        // Appends " 2", " 3", ... to baseName until exists(candidate) comes back false, so repeated
        // creates never overwrite an existing folder/file - including ones left over from an earlier
        // run, not just ones created earlier in the same batch.
        private static string GetUniqueName(string baseName, Func<string, bool> exists)
        {
            if (!exists(baseName))
            {
                return baseName;
            }

            int suffix = 2;
            string candidate;
            do
            {
                candidate = $"{baseName} {suffix}";
                suffix++;
            }
            while (exists(candidate));

            return candidate;
        }

        private static string Sanitize(string name)
        {
            char[] invalidChars = Path.GetInvalidFileNameChars();
            return new string(name.Where(c => !invalidChars.Contains(c)).ToArray()).Trim();
        }
    }
}
