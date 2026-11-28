namespace MediaScout.Messages
{
    // Published by SubtitleDownloadHelper after it writes a subtitle sidecar file - mirrors
    // ImageFileChangedMessage's role as the one choke point for "this file's bytes on disk just
    // changed", for any future UI that needs to react to a downloaded subtitle appearing.
    public sealed record SubtitleFileChangedMessage(string FilePath);
}
