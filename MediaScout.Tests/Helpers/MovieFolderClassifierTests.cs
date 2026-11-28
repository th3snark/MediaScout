using System;
using System.IO;
using System.Linq;
using MediaScout.Helpers;
using MediaScout.Tests.Support;
using Xunit;

namespace MediaScout.Tests
{
    // Movies may sit straight in the root or be grouped in genre folders; the classifier must find the movie folders
    // either way and leave a flat library exactly as it was.
    public class MovieFolderClassifierTests
    {
        private static readonly string[] Video = [".mkv", ".mp4", ".avi"];

        private static string[] Movies(ScoutHarness lib) =>
            [.. MovieFolderClassifier.Enumerate(lib.Root, Video).MovieFolders.Select(p => Path.GetRelativePath(lib.Root, p)).OrderBy(p => p, StringComparer.OrdinalIgnoreCase)];

        [Fact]
        public void FlatLibrary_ListsEveryFolder_IncludingEmptyOnes()
        {
            using ScoutHarness lib = new();
            lib.File(@"Heat (1995)\Heat.mkv");
            lib.File(@"Alien\Alien.mp4");
            lib.Folder("Brand New");

            Assert.Equal(["Alien", "Brand New", "Heat (1995)"], Movies(lib));
        }

        [Fact]
        public void GenreFolders_AreSeenThrough_AndNotListed()
        {
            using ScoutHarness lib = new();
            lib.File(@"Action\True Lies (1994)\movie.nfo");
            lib.File(@"Action\Apocalypto (2006)\Apocalypto (2006).mp4");
            lib.File(@"Comedy\Millers (2013)\Millers (2013).avi");

            Assert.Equal([@"Action\Apocalypto (2006)", @"Action\True Lies (1994)", @"Comedy\Millers (2013)"], Movies(lib));
        }

        [Fact]
        public void MixedFlatAndNested_AreBothFound()
        {
            using ScoutHarness lib = new();
            lib.File(@"Heat (1995)\Heat.mkv");
            lib.File(@"Action\True Lies (1994)\movie.nfo");

            Assert.Equal([@"Action\True Lies (1994)", "Heat (1995)"], Movies(lib));
        }

        [Fact]
        public void MovieWithSubsAndExtras_StaysOneMovie()
        {
            using ScoutHarness lib = new();
            lib.File(@"Man's Favorite Sport (1964)\movie.nfo");
            lib.File(@"Man's Favorite Sport (1964)\Subs\ENG.srt");
            lib.File(@"Heat (1995)\Heat.mkv");
            lib.File(@"Heat (1995)\Extras\Making of.mkv");
            lib.File(@"Heat (1995)\Extras\movie.nfo");

            Assert.Equal(["Heat (1995)", "Man's Favorite Sport (1964)"], Movies(lib));
        }

        [Fact]
        public void MultiDiscMovie_WithoutMetadata_StaysOneMovie()
        {
            using ScoutHarness lib = new();
            lib.File(@"Long Film\CD1\a.avi");
            lib.File(@"Long Film\CD2\b.avi");

            Assert.Equal(["Long Film"], Movies(lib));
        }

        [Fact]
        public void GenreFolderWithLooseVideo_GetsItsOwnUnsortedBucket()
        {
            using ScoutHarness lib = new();
            lib.File(@"Action\Heat.1995.mkv");
            lib.File(@"Action\True Lies (1994)\movie.nfo");

            MovieFolderClassifier.Result result = MovieFolderClassifier.Enumerate(lib.Root, Video);

            Assert.Equal([Path.Combine(lib.Root, "Action")], result.UnsortedContainers);
            Assert.Equal([Path.Combine(lib.Root, "Action", "True Lies (1994)")], result.MovieFolders);
        }

        [Fact]
        public void ExtensionMatch_IgnoresCase()
        {
            using ScoutHarness lib = new();
            lib.File(@"Action\Heat (1995)\HEAT.MKV");

            Assert.Equal([@"Action\Heat (1995)"], Movies(lib));
        }

        [Fact]
        public void DeepNesting_StopsAtTheDepthCap()
        {
            using ScoutHarness lib = new();
            lib.File(@"A\B\C\D\Movie\Movie.mkv");

            // Nothing within the cap looks like a movie, so the top folder is left as it always was: one entry.
            Assert.Equal(["A"], Movies(lib));
        }

        [Fact]
        public void GenreAndSubGenre_AreBothSeenThrough()
        {
            using ScoutHarness lib = new();
            lib.File(@"Action\Classic\Heat (1995)\Heat.mkv");

            Assert.Equal([@"Action\Classic\Heat (1995)"], Movies(lib));
        }

        // A NAS puts housekeeping folders beside every folder; they are never movies, and never make a genre folder look like one.
        [Fact]
        public void NasAndHiddenFolders_AreLeftOut()
        {
            using ScoutHarness lib = new();
            lib.File(@"@eaDir\thumb.mkv");
            lib.File(@"#recycle\old.mkv");
            lib.File(@".grab\x.mkv");
            lib.File(@"Action\@eaDir\thumb.mkv");
            lib.File(@"Action\Heat (1995)\Heat.mkv");

            Assert.Equal([@"Action\Heat (1995)"], Movies(lib));
        }

        // A genre folder whose movies are DVD or Blu-ray structures (no allowed video file of their own) is still seen through.
        [Fact]
        public void DiscStructureMovies_InAGenreFolder_AreFound()
        {
            using ScoutHarness lib = new();
            lib.File(@"Action\Heat (1995)\VIDEO_TS\VTS_01_1.VOB");
            lib.File(@"Action\Alien (1979)\BDMV\STREAM\00001.m2ts");
            lib.File(@"Action\True Lies (1994)\True Lies.iso");

            Assert.Equal([@"Action\Alien (1979)", @"Action\Heat (1995)", @"Action\True Lies (1994)"], Movies(lib));
        }

        // A movie with only a disc structure and an extras folder named the way Jellyfin and Emby read is one movie, not a genre.
        [Fact]
        public void ADiscMovieWithDeletedScenes_StaysOneMovie()
        {
            using ScoutHarness lib = new();
            lib.File(@"Heat (1995)\BDMV\index.bdmv");
            lib.File(@"Heat (1995)\Deleted Scenes\cut.mkv");

            Assert.Equal(["Heat (1995)"], Movies(lib));
        }

        [Fact]
        public void ThreeLevelsOfGrouping_AreSeenThrough()
        {
            using ScoutHarness lib = new();
            lib.File(@"4K\Action\Classic\Heat (1995)\Heat.mkv");

            Assert.Equal([@"4K\Action\Classic\Heat (1995)"], Movies(lib));
        }

        [Fact]
        public void RootChildNamedLikeExtras_IsStillListed()
        {
            using ScoutHarness lib = new();
            lib.File(@"Extras\Something.mkv");

            Assert.Equal(["Extras"], Movies(lib));
        }
    }
}
