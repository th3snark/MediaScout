using System;
using System.IO;
using MediaScout.GUITypes;
using MediaScout.Helpers;
using MediaScout.Models;
using Xunit;

namespace MediaScout.Tests
{
    public class OverrideStatusTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "MediaScoutOverrideStatus_" + Guid.NewGuid().ToString("N"));

        public OverrideStatusTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }

        [Fact]
        public void TVShow_StatusFollowsSidecarAndMatchedId()
        {
            TVShow show = new(_dir, "The Bridge", false) { ID = "A" };
            Assert.Equal(TitleOverridesStore.Status.None, show.OverrideStatus);

            TitleOverridesStore.Save(_dir, new TitleOverrides { MatchedId = "A", SeasonNameFormat = "{1}" });
            show.RefreshOverrideStatus();
            Assert.Equal(TitleOverridesStore.Status.Active, show.OverrideStatus);

            show.ID = "B";
            Assert.Equal(TitleOverridesStore.Status.InactiveDifferentMatch, show.OverrideStatus);

            show.ID = "A";
            Assert.Equal(TitleOverridesStore.Status.Active, show.OverrideStatus);

            TitleOverridesStore.Save(_dir, new TitleOverrides());
            show.RefreshOverrideStatus();
            Assert.Equal(TitleOverridesStore.Status.None, show.OverrideStatus);
        }

        [Fact]
        public void Movie_StatusFollowsSidecarAndMatchedId()
        {
            Movie movie = new(_dir, "Heat", false) { ID = "7" };
            TitleOverridesStore.Save(_dir, new TitleOverrides { MatchedId = "7", MovieFolderNameFormat = "{0}" });

            movie.RefreshOverrideStatus();
            Assert.Equal(TitleOverridesStore.Status.Active, movie.OverrideStatus);

            movie.ID = "8";
            Assert.Equal(TitleOverridesStore.Status.InactiveDifferentMatch, movie.OverrideStatus);
        }

        // A title freshly listed has not had Load() run, so its ID is not known yet; the badge must still say Active (not
        // "ignored") when the saved metadata carries the ID the overrides were authored for.
        [Fact]
        public void TVShow_ListedWithoutLoad_ReadsTheSavedIdFromTheNfo()
        {
            File.WriteAllText(Path.Combine(_dir, "tvshow.nfo"), "<tvshow><id>A</id><title>The Bridge</title></tvshow>");
            TitleOverridesStore.Save(_dir, new TitleOverrides { MatchedId = "A", SeasonNameFormat = "{1}" });

            Assert.Equal(TitleOverridesStore.Status.Active, new TVShow(_dir, "The Bridge", false).OverrideStatus);

            TitleOverridesStore.Save(_dir, new TitleOverrides { MatchedId = "OTHER", SeasonNameFormat = "{1}" });
            Assert.Equal(TitleOverridesStore.Status.InactiveDifferentMatch, new TVShow(_dir, "The Bridge", false).OverrideStatus);
        }

        [Fact]
        public void TVShow_ListedWithACorruptNfo_DoesNotThrowOrPrompt()
        {
            File.WriteAllText(Path.Combine(_dir, "tvshow.nfo"), "<tvshow><id>A");
            TitleOverridesStore.Save(_dir, new TitleOverrides { MatchedId = "A", SeasonNameFormat = "{1}" });

            Assert.Equal(TitleOverridesStore.Status.InactiveDifferentMatch, new TVShow(_dir, "The Bridge", false).OverrideStatus);
        }

        [Fact]
        public void Movie_ListedWithoutLoad_ReadsTheSavedIdFromTheNfo()
        {
            File.WriteAllText(Path.Combine(_dir, "movie.nfo"), "<movie><id>7</id><title>Heat</title></movie>");
            TitleOverridesStore.Save(_dir, new TitleOverrides { MatchedId = "7", MovieFolderNameFormat = "{0}" });

            Assert.Equal(TitleOverridesStore.Status.Active, new Movie(_dir, "Heat", false).OverrideStatus);
        }
    }
}
