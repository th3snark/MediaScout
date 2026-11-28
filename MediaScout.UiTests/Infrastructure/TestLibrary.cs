using System.Security;
using System.Xml.Linq;

namespace MediaScout.UiTests;

/// <summary>The scratch TV library and the user.config the app is started with (all test data; nothing from the real machine).</summary>
internal static class TestLibrary
{
    public const string WithOverrides = "The Bridge";
    public const string Ignored = "Storyville";
    public const string Plain = "Slow Horses";
    public const string NeverFetched = "Never Fetched";

    public const string MovieWithOverrides = "Heat";
    public const string MovieIgnored = "Alien";
    public const string MoviePlain = "Brazil";
    public const string MovieNeverFetched = "Unmatched Movie";

    // Three matched shows, no network needed: The Bridge has active overrides, Storyville has overrides authored for a
    // different series (inactive), Slow Horses has none.
    public static void Create(string tvRoot)
    {
        Show(tvRoot, WithOverrides, "1", "{\"MatchedId\":\"1\",\"TitleAtSave\":\"The Bridge\",\"SeasonNameFormat\":\"Season {1}\"}");
        Show(tvRoot, Ignored, "2", "{\"MatchedId\":\"OLD\",\"TitleAtSave\":\"Another Show\",\"SeasonNameFormat\":\"Season {1}\"}");
        Show(tvRoot, Plain, "3", null);
        Directory.CreateDirectory(Path.Combine(tvRoot, NeverFetched)); // no metadata: not matched to any series yet
    }

    // Same shape for movies: Heat has active overrides, Alien has overrides authored for another title, Brazil has none.
    public static void CreateMovies(string movieRoot)
    {
        Movie(movieRoot, MovieWithOverrides, "7", "{\"MatchedId\":\"7\",\"TitleAtSave\":\"Heat\",\"MovieFolderNameFormat\":\"{0}\"}");
        Movie(movieRoot, MovieIgnored, "8", "{\"MatchedId\":\"OLD\",\"TitleAtSave\":\"Another Movie\",\"MovieFolderNameFormat\":\"{0}\"}");
        Movie(movieRoot, MoviePlain, "9", null);
        Directory.CreateDirectory(Path.Combine(movieRoot, MovieNeverFetched));
        File.WriteAllText(Path.Combine(movieRoot, MovieNeverFetched, MovieNeverFetched + ".1080p.mkv"), "movie " + MovieNeverFetched);
    }

    private static void Movie(string movieRoot, string name, string id, string? overridesJson)
    {
        string folder = Path.Combine(movieRoot, name);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "movie.nfo"),
            $"<?xml version=\"1.0\" encoding=\"utf-8\"?><movie><id>{id}</id><title>{SecurityElement.Escape(name)}</title></movie>");
        File.WriteAllText(Path.Combine(folder, name + ".1080p.mkv"), "movie " + name);
        if (overridesJson is not null)
        {
            File.WriteAllText(Path.Combine(folder, "mediascout.overrides.json"), overridesJson);
        }
    }

    private static void Show(string tvRoot, string name, string id, string? overridesJson)
    {
        string folder = Path.Combine(tvRoot, name);
        Directory.CreateDirectory(Path.Combine(folder, "Season 01"));
        File.WriteAllText(Path.Combine(folder, "Season 01", $"{name.Replace(' ', '.')}.S01E01.mkv"), "episode " + name);
        File.WriteAllText(Path.Combine(folder, "tvshow.nfo"),
            $"<?xml version=\"1.0\" encoding=\"utf-8\"?><tvshow><id>{id}</id><title>{SecurityElement.Escape(name)}</title></tvshow>");
        if (overridesJson is not null)
        {
            File.WriteAllText(Path.Combine(folder, "mediascout.overrides.json"), overridesJson);
        }
    }

    // FirstRun=false skips the wizard; StartTab opens on TV Shows; TVFolders and MovieFolders point at the scratch libraries. Built with
    // XDocument because .NET's settings reader rejects the same content written on one line (it must be indented).
    public static string UserConfig(string tvRoot, string movieRoot, IReadOnlyDictionary<string, string>? overrides = null)
    {
        XNamespace xsi = "http://www.w3.org/2001/XMLSchema-instance";
        XNamespace xsd = "http://www.w3.org/2001/XMLSchema";

        static XElement Setting(string name, string serializeAs, object value) =>
            new("setting", new XAttribute("name", name), new XAttribute("serializeAs", serializeAs), new XElement("value", value));

        return new XDocument(
            new XDeclaration("1.0", "utf-8", null),
            new XElement("configuration",
                new XElement("userSettings",
                    new XElement("MediaScout.Properties.Settings",
                        Setting("FirstRun", "String", overrides?.GetValueOrDefault("FirstRun") ?? "False"),
                        Setting("StartTab", "String", overrides?.GetValueOrDefault("StartTab") ?? "TVSeries"),
                        Setting("StartMaximised", "String", overrides?.GetValueOrDefault("StartMaximised") ?? "False"),
                        // Naming that makes a per-title override visible, and no ffmpeg probing (it would download ffmpeg).
                        Setting("TVFolderNameFormat", "String", "{0} ({1})"),
                        Setting("SeasonNameFormat", "String", "{0} - Season {1}"),
                        Setting("FetchTechnicalInfo", "String", "False"),
                        Setting("FetchTVTechnicalInfo", "String", "False"),
                        Setting("TVFolders", "Xml",
                            new XElement("ArrayOfString", new XAttribute(XNamespace.Xmlns + "xsi", xsi), new XAttribute(XNamespace.Xmlns + "xsd", xsd),
                                new XElement("string", tvRoot))),
                        Setting("MovieFolders", "Xml",
                            new XElement("ArrayOfString", new XAttribute(XNamespace.Xmlns + "xsi", xsi), new XAttribute(XNamespace.Xmlns + "xsd", xsd),
                                new XElement("string", movieRoot))))))).ToString();
    }
}
