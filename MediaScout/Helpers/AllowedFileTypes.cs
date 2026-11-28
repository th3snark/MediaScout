using System;
using System.Collections.Generic;
using System.Linq;

namespace MediaScout.Helpers
{
    /// <summary>
    /// The video extensions the user allows (the Allowed File Types setting), read and compared in one place so every list,
    /// scan and rename agrees: ".MKV" is the same type as ".mkv", and a stray space after a ";" does not hide a type.
    /// </summary>
    public static class AllowedFileTypes
    {
        /// <summary>
        /// The video types a fresh install allows: the formats Kodi, Plex, Jellyfin and Emby commonly play. Disc images (.iso) and DVD
        /// files (.vob) are left out, as they are a structure rather than one video.
        /// </summary>
        public const string Common = ".avi;.mkv;.mp4;.m4v;.mov;.ts;.m2ts;.webm;.mpg;.mpeg;.ogm;.wmv;.divx;.dvr-ms";

        /// <summary>The setting's text with any of the <see cref="Common"/> types it lacks added at the end; the user's own entries stay as they are.</summary>
        public static string WithCommon(string? setting)
        {
            string[] current = Parse(setting);
            string[] missing = [.. Parse(Common).Where(type => !Contains(current, type))];
            return string.Join(";", [.. current, .. missing]);
        }

        /// <summary>The setting's text split into extensions (".mkv"), trimmed, with empty entries dropped.</summary>
        public static string[] Parse(string? setting) =>
            (setting ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        /// <summary>True when <paramref name="extension"/> (with its dot, as <see cref="System.IO.FileInfo.Extension"/> gives it) is allowed, whatever its capitals.</summary>
        public static bool Contains(IEnumerable<string>? allowed, string extension) =>
            allowed != null && allowed.Contains(extension, StringComparer.OrdinalIgnoreCase);
    }
}
