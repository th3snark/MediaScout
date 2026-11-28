using System.IO;
using System.Text.RegularExpressions;

namespace MediaScout.Helpers
{
    /// <summary>What a video file beside a movie or episode is, going by its name.</summary>
    public enum ExtraKind
    {
        /// <summary>A main video: the movie or the episode itself.</summary>
        None,
        Trailer,
        Sample,
        /// <summary>Any other extra the players know by a name suffix: -featurette, -behindthescenes, -deleted, -scene, -clip, -interview, -short, -other, -extra.</summary>
        Other,
    }

    /// <summary>
    /// Finds the trailers, samples and other extras that sit beside a main video. Jellyfin, Emby and Plex name them by suffix
    /// ("Heat (1995)-trailer.mkv", "Heat (1995)-featurette.mkv"); such a file must never be renamed as if it were the film.
    /// </summary>
    /// <remarks>
    /// A name is matched at its end, or after a separator, never just anywhere: "Trailer Park Boys" and "Sample Size" are titles.
    /// Trailer and sample take any of "-", ".", "_" or a space before them, as the players allow; the other extras only a hyphen,
    /// so an episode called "The Other" is not mistaken for one.
    /// </remarks>
    public static partial class ExtraFileNames
    {
        // "Heat-trailer", "Heat (1995) - Trailer", "trailer" on its own, or a dotted name that has the word between separators.
        [GeneratedRegex(@"^trailer$|[-._ ]trailer$|[-._]trailer(?![A-Za-z0-9])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex TrailerRegex();

        // The same for sample, and also the scene habit of putting it first: "sample-heat.mkv".
        [GeneratedRegex(@"^sample$|[-._ ]sample$|[-._]sample(?![A-Za-z0-9])|^sample[-._]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex SampleRegex();

        [GeneratedRegex(@"-(?:scene|clip|interview|behindthescenes|deleted|deletedscene|featurette|short|other|extra)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex OtherExtraRegex();

        // For an episode, only the plain endings count (a middle-of-the-name "trailer" is more likely part of the episode's title).
        [GeneratedRegex(@"^(?:trailer|sample)$|[-._ ](?:trailer|sample)$|^sample[-._]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex EpisodeTrailerOrSampleRegex();

        /// <summary>What a movie folder's video is, from its file name (with or without the extension).</summary>
        public static ExtraKind Classify(string fileName)
        {
            string name = Path.GetFileNameWithoutExtension(fileName);
            if (TrailerRegex().IsMatch(name))
            {
                return ExtraKind.Trailer;
            }

            if (SampleRegex().IsMatch(name))
            {
                return ExtraKind.Sample;
            }

            return OtherExtraRegex().IsMatch(name) ? ExtraKind.Other : ExtraKind.None;
        }

        /// <summary>True when an episode folder's video is a trailer, sample or other extra rather than an episode.</summary>
        public static bool IsEpisodeExtra(string fileName)
        {
            string name = Path.GetFileNameWithoutExtension(fileName);
            return EpisodeTrailerOrSampleRegex().IsMatch(name) || OtherExtraRegex().IsMatch(name);
        }
    }
}
