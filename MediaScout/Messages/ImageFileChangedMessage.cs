namespace MediaScout.Messages
{
    // Published by ImageDownloadHelper after it successfully writes an image file - the one choke
    // point every poster/backdrop/banner/actor-thumb download in the app already passes through.
    // ImageLoader forwards this to its own ImageFileChanged event (see SingleInstanceManager's
    // registration), which ImageUserControl subscribes to weakly so a control already displaying
    // FilePath can reload it - covering the case a plain SourcePath re-assignment misses: the scan
    // wrote new bytes to the SAME path the control is already showing, so the DP's own change
    // detection never fires.
    public sealed record ImageFileChangedMessage(string FilePath);
}
