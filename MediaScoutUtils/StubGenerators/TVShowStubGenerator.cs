using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MediaScout.Models.XML;

namespace MediaScoutUtils.StubGenerators
{
    // Stubs out a TV Show folder tree matching MediaScout's real on-disk convention (confirmed
    // against TV Shows\Breaking Bad\ on this machine, and this session's manually-built Storyville/
    // Simpsons stress-test fixtures): {ShowName}\Season {N}\ (or \Specials\), episode video named
    // "{ShowName} - S{season}E{episode}.{ext}", and - when includeMetadata is set - a per-episode
    // metadata\{episode}.xml sidecar (EpisodeXML) plus a show-root series.xml (TVShowXML).
    // Episode.FileSizeBytes reads StreamDetails/SourceFileSizeBytes from that sidecar, not the video
    // file's live length, so leaving includeMetadata unchecked reproduces a deliberately-unprocessed
    // show (as this session's Simpsons fixture was, to exercise MediaScout's own Process pipeline).
    //
    // Each season carries the exact episode numbers to write (not just a count) - real shows on TVDB
    // don't always number episodes consecutively within a season (e.g. Breaking Bad's Specials season
    // skips 6-19), so writing 1..N would fabricate episodes that were never on TVDB. See
    // ParseEpisodeSpec/FormatEpisodeSpec below for the grid's editable text representation of that list.
    public static class TVShowStubGenerator
    {
        // dummyFileName, when non-empty, replaces the show name in each episode's video/sidecar base
        // name (e.g. "foobar - S01E01.avi" instead of "{ShowName} - S01E01.avi") while still appending
        // the season/episode suffix so episodes in the same season folder stay unique. The show folder
        // and series.xml still use the real showName either way, since that's what MediaScout scans by.
        //
        // unsorted drops every episode video straight into libraryRoot instead of the usual
        // {ShowName}\Season {N}\ tree, simulating files that haven't been organized/processed yet -
        // metadata is always skipped in this mode (regardless of includeMetadata), since series.xml/
        // episode sidecars have no per-show or per-season folder to live in when everything is flattened
        // into one shared root.
        //
        // Whichever name would otherwise collide with something already on disk - the show folder in
        // sorted mode, every one of this show's episode files in unsorted mode - gets a " 2", " 3", ...
        // suffix, continuing past any pre-existing numbered stubs rather than restarting from 1, so a
        // multi-count create (see MainForm) or a repeat run never overwrites an earlier show's files.
        public static string Create(string libraryRoot, string showName, IReadOnlyList<(string SeasonLabel, IReadOnlyList<int> EpisodeNumbers)> seasons, string extension, bool includeMetadata, string? dummyFileName, bool unsorted, IProgress<int> episodeProgress)
        {
            bool writeMetadata = includeMetadata && !unsorted;
            string showFolderPath;
            string episodeBaseName;

            if (unsorted)
            {
                Directory.CreateDirectory(libraryRoot);
                string baseEpisodeName = string.IsNullOrWhiteSpace(dummyFileName) ? showName : dummyFileName;
                episodeBaseName = GetUniqueName(baseEpisodeName, name => AnyEpisodeFileExists(libraryRoot, name, extension, seasons));
                showFolderPath = libraryRoot;
            }
            else
            {
                string uniqueFolderName = GetUniqueName(Sanitize(showName), name => Directory.Exists(Path.Combine(libraryRoot, name)));
                showFolderPath = Path.Combine(libraryRoot, uniqueFolderName);
                Directory.CreateDirectory(showFolderPath);
                episodeBaseName = string.IsNullOrWhiteSpace(dummyFileName) ? showName : dummyFileName;
            }

            if (writeMetadata)
            {
                TVShowXML showXML = new()
                {
                    SeriesName = showName,
                    Overview = "Stress-test placeholder show."
                };
                showXML.SaveXML(showFolderPath);
            }

            int episodesDone = 0;
            foreach ((string seasonLabel, IReadOnlyList<int> episodeNumbers) in seasons)
            {
                bool isSpecials = string.Equals(seasonLabel, "Specials", StringComparison.OrdinalIgnoreCase);
                string seasonFolderPath = unsorted ? libraryRoot : Path.Combine(showFolderPath, isSpecials ? "Specials" : $"Season {seasonLabel}");
                Directory.CreateDirectory(seasonFolderPath);

                string metadataFolderPath = Path.Combine(seasonFolderPath, "metadata");
                if (writeMetadata)
                {
                    Directory.CreateDirectory(metadataFolderPath);
                }

                // Kodi/XBMC convention: Specials use season number 00 in the filename/XML, regardless
                // of the "Specials" folder name itself.
                string seasonNumberForXml = isSpecials ? "0" : seasonLabel;

                foreach (int episodeNumber in episodeNumbers)
                {
                    string baseFileName = GetEpisodeBaseFileName(episodeBaseName, seasonLabel, episodeNumber);
                    string videoPath = Path.Combine(seasonFolderPath, baseFileName + extension);
                    long sizeBytes = HelperRoutines.CreateDummyMediaFile(videoPath);

                    if (writeMetadata)
                    {
                        EpisodeXML episodeXML = new()
                        {
                            EpisodeName = $"Episode {episodeNumber}",
                            EpisodeNumber = episodeNumber.ToString(),
                            SeasonNumber = seasonNumberForXml,
                            Overview = "Stress-test placeholder episode.",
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
                        episodeXML.SaveXML(seasonFolderPath, baseFileName);
                    }

                    episodesDone++;
                    episodeProgress?.Report(episodesDone);
                }
            }

            return showFolderPath;
        }

        // Only ever deletes the exact path/files it itself would create (never an arbitrary
        // caller-supplied path), as a basic safety rail for the form's Delete button. In unsorted mode
        // there's no per-show folder to remove, so seasons (the same season/episode list the grid would
        // pass to Create) is used to delete just the matching episode files out of libraryRoot.
        public static void Delete(string libraryRoot, string showName, IReadOnlyList<(string SeasonLabel, IReadOnlyList<int> EpisodeNumbers)>? seasons, string extension, string? dummyFileName, bool unsorted)
        {
            if (!unsorted)
            {
                string showFolderPath = Path.Combine(libraryRoot, Sanitize(showName));
                if (Directory.Exists(showFolderPath))
                {
                    Directory.Delete(showFolderPath, recursive: true);
                }
                return;
            }

            string episodeBaseName = string.IsNullOrWhiteSpace(dummyFileName) ? showName : dummyFileName;
            foreach ((string seasonLabel, IReadOnlyList<int> episodeNumbers) in seasons!)
            {
                foreach (int episodeNumber in episodeNumbers)
                {
                    string videoPath = Path.Combine(libraryRoot, GetEpisodeBaseFileName(episodeBaseName, seasonLabel, episodeNumber) + extension);
                    if (File.Exists(videoPath))
                    {
                        File.Delete(videoPath);
                    }
                }
            }
        }

        private static string GetSeasonNumberForFileName(string seasonLabel)
        {
            return string.Equals(seasonLabel, "Specials", StringComparison.OrdinalIgnoreCase) ? "00" : seasonLabel;
        }

        private static string GetEpisodeBaseFileName(string episodeBaseName, string seasonLabel, int episodeNumber)
        {
            return $"{episodeBaseName} - S{GetSeasonNumberForFileName(seasonLabel)}E{episodeNumber:D2}";
        }

        // Unsorted mode's collision check for GetUniqueName: true if ANY episode this show would write
        // already exists under candidateEpisodeBaseName, so a repeat/multi-count create only accepts a
        // name once the whole batch of episode files is clear, not just the first one.
        private static bool AnyEpisodeFileExists(string libraryRoot, string candidateEpisodeBaseName, string extension, IReadOnlyList<(string SeasonLabel, IReadOnlyList<int> EpisodeNumbers)> seasons)
        {
            foreach ((string seasonLabel, IReadOnlyList<int> episodeNumbers) in seasons)
            {
                foreach (int episodeNumber in episodeNumbers)
                {
                    string videoPath = Path.Combine(libraryRoot, GetEpisodeBaseFileName(candidateEpisodeBaseName, seasonLabel, episodeNumber) + extension);
                    if (File.Exists(videoPath))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // Appends " 2", " 3", ... to baseName until exists(candidate) comes back false, so repeated
        // creates never overwrite an existing folder/file(s) - including ones left over from an earlier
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

        // Parses the season grid's editable "Episodes" cell text into the exact episode numbers to
        // create. Accepts a bare count ("10", meaning episodes 1-10 - the pre-existing manual-entry
        // convention, kept so Add Season Row/Quick Fill still "just work") or an explicit comma-separated
        // list of numbers and/or inclusive ranges ("1-5,20-25"), which is how real TVDB data with gaps
        // (e.g. Breaking Bad's Specials season, missing 6-19) gets represented. Result is sorted/deduped.
        public static IReadOnlyList<int> ParseEpisodeSpec(string spec)
        {
            if (string.IsNullOrWhiteSpace(spec))
            {
                throw new FormatException("Episodes value is empty.");
            }

            if (int.TryParse(spec.Trim(), out int plainCount))
            {
                if (plainCount <= 0)
                {
                    throw new FormatException($"\"{spec}\" is not a positive episode count.");
                }

                return Enumerable.Range(1, plainCount).ToList();
            }

            HashSet<int> episodeNumbers = [];
            foreach (string token in spec.Split(','))
            {
                string trimmedToken = token.Trim();
                if (trimmedToken.Length == 0)
                {
                    continue;
                }

                string[] rangeParts = trimmedToken.Split('-');
                if (rangeParts.Length == 1)
                {
                    if (!int.TryParse(rangeParts[0], out int episodeNumber))
                    {
                        throw new FormatException($"\"{trimmedToken}\" in \"{spec}\" is not a valid episode number.");
                    }

                    episodeNumbers.Add(episodeNumber);
                }
                else if (rangeParts.Length == 2 &&
                    int.TryParse(rangeParts[0], out int rangeStart) &&
                    int.TryParse(rangeParts[1], out int rangeEnd) &&
                    rangeStart <= rangeEnd)
                {
                    for (int episodeNumber = rangeStart; episodeNumber <= rangeEnd; episodeNumber++)
                    {
                        episodeNumbers.Add(episodeNumber);
                    }
                }
                else
                {
                    throw new FormatException($"\"{trimmedToken}\" in \"{spec}\" is not a valid episode number or range (e.g. \"20-25\").");
                }
            }

            if (episodeNumbers.Count == 0)
            {
                throw new FormatException($"\"{spec}\" contains no episode numbers.");
            }

            return episodeNumbers.OrderBy(n => n).ToList();
        }

        // Inverse of ParseEpisodeSpec: compacts a set of actual episode numbers (as returned by TVDB)
        // into the shortest range/list text the grid's "Episodes" cell can display and round-trip, e.g.
        // {1,2,3,4,5,20,21,22,23,24,25} -> "1-5,20-25".
        public static string FormatEpisodeSpec(IEnumerable<int> episodeNumbers)
        {
            List<int> sorted = episodeNumbers.Distinct().OrderBy(n => n).ToList();
            List<string> runs = [];

            int runIndex = 0;
            while (runIndex < sorted.Count)
            {
                int runStart = sorted[runIndex];
                int runEnd = runStart;
                while (runIndex + 1 < sorted.Count && sorted[runIndex + 1] == runEnd + 1)
                {
                    runIndex++;
                    runEnd = sorted[runIndex];
                }

                runs.Add(runStart == runEnd ? runStart.ToString() : $"{runStart}-{runEnd}");
                runIndex++;
            }

            return string.Join(",", runs);
        }
    }
}
