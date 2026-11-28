namespace MediaScout.Models
{
    // Per-title naming overrides, stored as a sidecar JSON beside the media (see TitleOverridesStore).
    // Every format is nullable: null/blank means "inherit the global setting". Deliberately limited to
    // the naming formats - detection keywords stay global so season/specials detection and naming
    // cannot disagree.
    public class TitleOverrides
    {
        // The matched series/movie ID these overrides were authored for. They apply only while the
        // title is still matched to this ID, so re-matching the folder to a different series never
        // inherits the old series' formats.
        public string? MatchedId { get; set; }

        // Title at save time - informational only (shown when the overrides are inactive).
        public string? TitleAtSave { get; set; }

        public string? TVFolderNameFormat { get; set; }
        public string? SeasonNameFormat { get; set; }
        public string? SpecialNameFormat { get; set; }
        public string? TVFileNameFormat { get; set; }

        public string? MovieFolderNameFormat { get; set; }
        public string? MovieFileNameFormat { get; set; }

        public bool IsEmpty =>
            string.IsNullOrWhiteSpace(TVFolderNameFormat) && string.IsNullOrWhiteSpace(SeasonNameFormat) &&
            string.IsNullOrWhiteSpace(SpecialNameFormat) && string.IsNullOrWhiteSpace(TVFileNameFormat) &&
            string.IsNullOrWhiteSpace(MovieFolderNameFormat) && string.IsNullOrWhiteSpace(MovieFileNameFormat);
    }
}
