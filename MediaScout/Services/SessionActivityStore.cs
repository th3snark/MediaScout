using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using MediaScout.Helpers;

namespace MediaScout.Services
{
    /// <summary>What has been done to a movie or TV show during a session (shown as small badges in the list).</summary>
    [Flags]
    public enum SessionActivity
    {
        None = 0,
        Processed = 1,
        Fetched = 2,
        Stripped = 4,
        Artwork = 8,
        Subtitles = 16,
    }

    /// <summary>
    /// A record of what the user has done to each movie / TV show folder this session, kept apart from the list items
    /// (which are discarded and rebuilt on every reload) and keyed by folder path. Opt-in: while <see cref="Enabled"/> is
    /// false nothing is recorded. With <see cref="Keep"/> it is saved when the app closes and reloaded when it starts.
    /// </summary>
    public sealed class SessionActivityStore
    {
        private static readonly SessionActivity[] AllKinds =
            [SessionActivity.Processed, SessionActivity.Fetched, SessionActivity.Stripped, SessionActivity.Artwork, SessionActivity.Subtitles];

        private readonly object _gate = new();
        private readonly Dictionary<string, Dictionary<SessionActivity, DateTime>> _entries = [with(StringComparer.OrdinalIgnoreCase)];

        /// <summary>The store the app and its list rows share.</summary>
        public static SessionActivityStore Current { get; } = new();

        /// <summary>Raised after the record changes: the folder path that changed, or null when many may have (cleared, switched on or off, loaded).</summary>
        public event Action<string?>? Changed;

        public bool Enabled
        {
            get;
            set
            {
                if (field != value)
                {
                    field = value;
                    Changed?.Invoke(null);
                }
            }
        }

        /// <summary>Whether the record is saved on exit and reloaded at start-up.</summary>
        public bool Keep { get; set; }

        /// <summary>The same folder spelled two ways (trailing slash, case) is one entry.</summary>
        public static string Normalise(string path) => path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        public void Record(string? folderPath, SessionActivity kind) => Record(folderPath, kind, DateTime.Now);

        public void Record(string? folderPath, SessionActivity kind, DateTime when)
        {
            if (!Enabled || string.IsNullOrWhiteSpace(folderPath) || kind == SessionActivity.None)
            {
                return;
            }

            string key = Normalise(folderPath);
            lock (_gate)
            {
                if (!_entries.TryGetValue(key, out Dictionary<SessionActivity, DateTime>? entry))
                {
                    _entries[key] = entry = [];
                }

                entry[kind] = when;
            }

            Changed?.Invoke(key);
        }

        /// <summary>What has been done to the folder, each kind with when it last happened (empty if nothing).</summary>
        public IReadOnlyDictionary<SessionActivity, DateTime> Get(string? folderPath)
        {
            Dictionary<SessionActivity, DateTime> copy = [];
            if (string.IsNullOrWhiteSpace(folderPath))
            {
                return copy;
            }

            lock (_gate)
            {
                if (_entries.TryGetValue(Normalise(folderPath), out Dictionary<SessionActivity, DateTime>? entry))
                {
                    copy = [with(entry)];
                }
            }

            return copy;
        }

        /// <summary>Carries a folder's record to its new path after a rename, or merges it into the folder it was merged into (the later time wins per kind).</summary>
        public void Move(string? oldPath, string? newPath)
        {
            if (string.IsNullOrWhiteSpace(oldPath) || string.IsNullOrWhiteSpace(newPath))
            {
                return;
            }

            string from = Normalise(oldPath);
            string to = Normalise(newPath);
            if (string.Equals(from, to, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            lock (_gate)
            {
                if (!_entries.Remove(from, out Dictionary<SessionActivity, DateTime>? moved))
                {
                    return;
                }

                if (!_entries.TryGetValue(to, out Dictionary<SessionActivity, DateTime>? target))
                {
                    _entries[to] = moved;
                }
                else
                {
                    foreach ((SessionActivity kind, DateTime when) in moved)
                    {
                        if (!target.TryGetValue(kind, out DateTime existing) || existing < when)
                        {
                            target[kind] = when;
                        }
                    }
                }
            }

            Changed?.Invoke(null);
        }

        public void Clear()
        {
            lock (_gate)
            {
                _entries.Clear();
            }

            Changed?.Invoke(null);
        }

        public int Count
        {
            get
            {
                lock (_gate)
                {
                    return _entries.Count;
                }
            }
        }

        /// <summary>Saves the record as JSON (folder path to kind to ISO time). The file is written whole and swapped in, so a crash cannot leave half of it.</summary>
        public void Save(string file)
        {
            Dictionary<string, Dictionary<string, string>> snapshot;
            lock (_gate)
            {
                snapshot = _entries.ToDictionary(
                    pair => pair.Key,
                    pair => pair.Value.ToDictionary(kind => kind.Key.ToString(), kind => kind.Value.ToString("o", CultureInfo.InvariantCulture)));
            }

            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            AtomicFile.WriteAllText(file, JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true }));
        }

        /// <summary>
        /// Replaces the record with the saved one, dropping folders that no longer exist. A missing or unreadable file is
        /// not an error (the record simply starts empty).
        /// </summary>
        public void Load(string file)
        {
            Dictionary<string, Dictionary<SessionActivity, DateTime>> loaded = [with(StringComparer.OrdinalIgnoreCase)];

            try
            {
                if (File.Exists(file))
                {
                    Dictionary<string, Dictionary<string, string>>? saved =
                        JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(File.ReadAllText(file));

                    foreach ((string path, Dictionary<string, string> kinds) in saved ?? [])
                    {
                        if (!Directory.Exists(path))
                        {
                            continue;
                        }

                        Dictionary<SessionActivity, DateTime> entry = [];
                        foreach ((string name, string time) in kinds)
                        {
                            if (Enum.TryParse(name, out SessionActivity kind) && AllKinds.Contains(kind)
                                && DateTime.TryParse(time, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime when))
                            {
                                entry[kind] = when;
                            }
                        }

                        if (entry.Count > 0)
                        {
                            loaded[Normalise(path)] = entry;
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
            {
                loaded.Clear();
            }

            lock (_gate)
            {
                _entries.Clear();
                foreach ((string key, Dictionary<SessionActivity, DateTime> entry) in loaded)
                {
                    _entries[key] = entry;
                }
            }

            Changed?.Invoke(null);
        }

        /// <summary>Where the record is kept when <see cref="Keep"/> is on.</summary>
        public static string DefaultFile => Path.Combine(UserDataLocations.SessionFolder, "session-activity.json");

        /// <summary>Saves to <see cref="DefaultFile"/> when Keep is on; otherwise removes any saved file so an old record cannot come back later.</summary>
        public void SaveOnExit()
        {
            try
            {
                if (Enabled && Keep)
                {
                    Save(DefaultFile);
                }
                else if (File.Exists(DefaultFile))
                {
                    File.Delete(DefaultFile);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Losing the badges is not worth a message at shutdown.
            }
        }

        /// <summary>Loads <see cref="DefaultFile"/> when Keep is on.</summary>
        public void LoadAtStart()
        {
            if (Enabled && Keep)
            {
                Load(DefaultFile);
            }
        }
    }
}
