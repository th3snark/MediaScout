namespace MediaScout.UiTests;

// Fetch and Strip through the real exe, TV and movies. Fetch writes metadata only when a metadata format is ticked in Settings
// (neither is by default), so those tests tick Kodi metadata for their duration and put it back.
public static class FetchStripSupport
{
    // A real image: the app decodes artwork when a title is selected, and junk bytes make it raise an error dialog.
    private static readonly byte[] OnePixelPng = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    public static void Plant(string folder, params string[] files)
    {
        foreach (string file in files)
        {
            File.WriteAllBytes(Path.Combine(folder, file), OnePixelPng);
        }
    }
}
