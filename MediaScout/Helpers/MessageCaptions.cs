namespace MediaScout.Helpers
{
    /// <summary>
    /// Captions of the app's message boxes, one per function and all starting "MediaScout - ". A native message box cannot carry
    /// an automation id, so the caption is its identity: a UI test (or a person reading a screenshot) can tell a Strip
    /// confirmation from a Clear Naming Overrides one. Anything specific (a show, a file, a preset) goes in the message text,
    /// never the caption. Windows and dialogs are named in <see cref="DialogNames"/>.
    /// </summary>
    public static class MessageCaptions
    {
        public const string Strip = "MediaScout - Strip";
        public const string ClearNamingOverrides = "MediaScout - Clear Naming Overrides";
        public const string MatchRequired = "MediaScout - Match Required";
        public const string DeleteImage = "MediaScout - Delete Image";
        public const string Folders = "MediaScout - Folders";
        public const string Subtitles = "MediaScout - Subtitles";
        public const string Presets = "MediaScout - Presets";
        public const string ResetSettings = "MediaScout - Reset Settings";
        public const string ClearCache = "MediaScout - Clear Cache";
        public const string Update = "MediaScout - Update";
        public const string OverwriteFile = "MediaScout - Overwrite File";
        public const string Error = "MediaScout - Error";
        public const string Confirm = "MediaScout - Confirm";
    }
}
