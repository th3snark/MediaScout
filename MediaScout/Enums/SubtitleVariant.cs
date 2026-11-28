namespace MediaScout.Enums
{
    // Which flavor of a language's subtitle a sidecar file represents, expressed in its filename as
    // the Kodi/Plex/Jellyfin-recognized ".forced."/".sdh." infix between the language code and
    // extension (Full carries no infix at all).
    public enum SubtitleVariant
    {
        Full,
        Forced,
        Sdh,
    }
}
