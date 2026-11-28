namespace MediaScoutUtils.StubGenerators
{
    // DummyMediaFile.avi's real probed technical specs (confirmed against real StreamDetails sidecar
    // XML written by MediaScout itself for files copied from it). MediaScoutUtils has no ffprobe
    // integration, so these are hardcoded rather than measured - only SourceFileSizeBytes varies, and
    // that's read from the actual copied byte count (see HelperRoutines.CreateDummyMediaFile), not
    // hardcoded here.
    internal static class DummyVideoSpecs
    {
        internal const string VideoCodec = "msrle";
        internal const int Width = 165;
        internal const int Height = 97;
        internal const double AspectRatio = 1.7;
        internal const double DurationSeconds = 4.9;
        internal const int AudioChannels = 0;
    }
}
