using System;

namespace MediaScout.Helpers
{
    /// <summary>
    /// Shared artwork-ordering rule for TVDB's Artwork.Language and TMDB's MovieImage.Iso639_1 -
    /// both mapping layers sort candidate posters/backdrops/banners by this rank (descending) before
    /// a secondary sort by score, so the item that lands at index 0 (what unattended/silent Process
    /// downloads use) is the user's configured language, falling back to null/textless "original key
    /// art" over some other, non-preferred language.
    /// </summary>
    public static class ArtworkLanguageRanker
    {
        public static int LanguageRank(string? artworkLanguage, string? preferredLanguage)
        {
            if (!string.IsNullOrEmpty(preferredLanguage) && string.Equals(artworkLanguage, preferredLanguage, StringComparison.OrdinalIgnoreCase))
            {
                return 2;
            }

            if (string.IsNullOrEmpty(artworkLanguage))
            {
                return 1;
            }

            return 0;
        }
    }
}
