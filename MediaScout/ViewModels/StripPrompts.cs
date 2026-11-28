namespace MediaScout.ViewModels
{
    /// <summary>The questions asked before metadata and images are deleted, one per scope.</summary>
    public static class StripPrompts
    {
        private const string Lead = "Are you sure you want to delete all Metadata and images for ";

        /// <summary>Marks a prompt as a Deep Strip, which the user asks for by holding Ctrl.</summary>
        public static string WithDeepStrip(string message, bool deepStrip) => deepStrip ? message + " (Deep Strip)" : message;

        public static string TVShow(string? name) => $"{Lead}this series (\"{name}\")?";

        public static string TVShows(bool all) => Lead + (all ? "all TV Shows?" : "selected TV Shows?");

        public static string Season(string? name) => $"{Lead}this season (\"{name}\")?";

        public static string Seasons(string? showName, bool all) => Lead + (all ? $"all seasons of \"{showName}\"?" : $"the selected seasons of \"{showName}\"?");

        public static string Episode(string? name) => $"{Lead}this episode (\"{name}\")?";

        public static string Episodes(string? seasonName, bool all) => Lead + (all ? $"all episodes of \"{seasonName}\"?" : $"the selected episodes of \"{seasonName}\"?");

        public static string Movie(string? name) => $"{Lead}this Movie (\"{name}\")?";

        public static string Movies(bool all) => Lead + (all ? "all Movies?" : "selected Movies?");

        public static string MovieFile(string? name) => $"{Lead}this Movie File (\"{name}\")?";

        public static string MovieFiles(string? movieName, bool all) => Lead + (all ? $"all Movie Files of \"{movieName}\"?" : $"the selected Movie Files of \"{movieName}\"?");
    }
}
