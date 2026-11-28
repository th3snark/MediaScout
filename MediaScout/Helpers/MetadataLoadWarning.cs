using System;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Messages;

namespace MediaScout.Helpers
{
    /// <summary>
    /// A metadata file (tvshow.nfo, series.xml, movie.nfo, ...) that cannot be parsed is reported as a transcript warning, never a
    /// modal box: these loads run in the middle of Process, Fetch and Reload batches, which must not wait for someone to click OK.
    /// The file is left untouched and the title is treated as having no metadata yet.
    /// </summary>
    internal static class MetadataLoadWarning
    {
        public static void Report(string? file, Exception ex) =>
            WeakReferenceMessenger.Default.Send(new TranscriptLineMessage(
                string.Format("Failed to load metadata from \"{0}\": {1}", file, ex.Message), MediaScoutMessage.MessageType.Warning));
    }
}
