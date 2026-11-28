namespace MediaScout.Enums
{
    // Where MediaScout writes/looks for downloaded external subtitle sidecar files. NextToVideo works
    // out of the box with Kodi, Plex, Emby, and Jellyfin alike; CustomFolder mirrors Kodi's own
    // Settings > Player > Language > "Custom subtitle folder" option and only works for Kodi, and only
    // when that folder matches the one configured there - Plex/Emby/Jellyfin have no equivalent and
    // will never find subtitles placed there.
    public enum SubtitleStorageLocation
    {
        NextToVideo,
        CustomFolder,
    }
}
