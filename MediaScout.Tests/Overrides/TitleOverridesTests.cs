using System;
using System.IO;
using MediaScout.Helpers;
using MediaScout.Models;
using MediaScout.Scouts;
using Xunit;

namespace MediaScout.Tests
{
    public class TitleOverridesTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "MediaScoutOverrides_" + Guid.NewGuid().ToString("N"));

        public TitleOverridesTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }

        [Fact]
        public void SaveLoad_RoundTrips()
        {
            TitleOverridesStore.Save(_dir, new TitleOverrides { MatchedId = "42", TitleAtSave = "Storyville", SeasonNameFormat = "{1}" });

            TitleOverrides? loaded = TitleOverridesStore.Load(_dir);

            Assert.NotNull(loaded);
            Assert.Equal("42", loaded.MatchedId);
            Assert.Equal("{1}", loaded.SeasonNameFormat);
            Assert.Null(loaded.SpecialNameFormat);
        }

        [Fact]
        public void Save_EmptyOverrides_DeletesSidecar()
        {
            TitleOverridesStore.Save(_dir, new TitleOverrides { MatchedId = "42", SeasonNameFormat = "{1}" });
            Assert.True(File.Exists(TitleOverridesStore.GetPath(_dir)));

            TitleOverridesStore.Save(_dir, new TitleOverrides { MatchedId = "42", SeasonNameFormat = "  " });

            Assert.False(File.Exists(TitleOverridesStore.GetPath(_dir)));
        }

        [Fact]
        public void Clear_RemovesSidecarOnce()
        {
            TitleOverridesStore.Save(_dir, new TitleOverrides { MatchedId = "42", SeasonNameFormat = "{1}" });

            Assert.True(TitleOverridesStore.Clear(_dir, recycle: false));
            Assert.False(File.Exists(TitleOverridesStore.GetPath(_dir)));
            Assert.False(TitleOverridesStore.Clear(_dir, recycle: false));
        }

        [Fact]
        public void Clear_RemovesIgnoredSidecarToo()
        {
            TitleOverridesStore.Save(_dir, new TitleOverrides { MatchedId = "A", SeasonNameFormat = "{1}" });
            Assert.Equal(TitleOverridesStore.Status.InactiveDifferentMatch, TitleOverridesStore.Evaluate(TitleOverridesStore.Load(_dir), "B"));

            Assert.True(TitleOverridesStore.Clear(_dir, recycle: false));
            Assert.Equal(TitleOverridesStore.Status.None, TitleOverridesStore.Evaluate(TitleOverridesStore.Load(_dir), "B"));
        }

        [Fact]
        public void Load_MalformedOrMissing_ReturnsNull()
        {
            Assert.Null(TitleOverridesStore.Load(_dir));

            File.WriteAllText(TitleOverridesStore.GetPath(_dir), "{ not json");

            Assert.Null(TitleOverridesStore.Load(_dir));
        }

        [Fact]
        public void Evaluate_AppliesOnlyToSameMatchedId()
        {
            TitleOverrides overrides = new() { MatchedId = "A", SeasonNameFormat = "{1}" };

            Assert.Equal(TitleOverridesStore.Status.Active, TitleOverridesStore.Evaluate(overrides, "A"));
            Assert.Equal(TitleOverridesStore.Status.InactiveDifferentMatch, TitleOverridesStore.Evaluate(overrides, "B"));
            Assert.Equal(TitleOverridesStore.Status.InactiveDifferentMatch, TitleOverridesStore.Evaluate(overrides, null));
            Assert.Equal(TitleOverridesStore.Status.None, TitleOverridesStore.Evaluate(null, "A"));
            Assert.Equal(TitleOverridesStore.Status.None, TitleOverridesStore.Evaluate(new TitleOverrides { MatchedId = "A" }, "A"));
        }

        [Fact]
        public void Evaluate_SidecarWithoutMatchedId_NeverApplies()
        {
            TitleOverrides overrides = new() { SeasonNameFormat = "{1}" };

            Assert.Equal(TitleOverridesStore.Status.InactiveDifferentMatch, TitleOverridesStore.Evaluate(overrides, null));
            Assert.Equal(TitleOverridesStore.Status.InactiveDifferentMatch, TitleOverridesStore.Evaluate(overrides, "A"));
        }

        [Fact]
        public void TVWithOverrides_InheritsBlanksAndKeepsSpecialsIndependent()
        {
            TVScoutOptions global = new()
            {
                TVFolderNameFormat = "{0} ({1})",
                SeasonNameFormat = "Season {1}",
                SpecialNameFormat = "Specials",
                TVFileNameFormat = "{0} - {1}x{3} - {2}"
            };

            TVScoutOptions result = global.WithOverrides(new TitleOverrides { SeasonNameFormat = "{1}", TVFolderNameFormat = "" });

            Assert.Equal("{1}", result.SeasonNameFormat);
            Assert.Equal("{0} ({1})", result.TVFolderNameFormat);
            Assert.Equal("Specials", result.SpecialNameFormat);
            Assert.Equal("{0} - {1}x{3} - {2}", result.TVFileNameFormat);
            Assert.Equal("Season {1}", global.SeasonNameFormat);
        }

        [Fact]
        public void MovieWithOverrides_InheritsBlanks()
        {
            MovieScoutOptions global = new() { MovieFolderNameFormat = "{0} ({1})", MovieFileNameFormat = "{0}" };

            MovieScoutOptions result = global.WithOverrides(new TitleOverrides { MovieFolderNameFormat = "{0}" });

            Assert.Equal("{0}", result.MovieFolderNameFormat);
            Assert.Equal("{0}", result.MovieFileNameFormat);
            Assert.Equal("{0} ({1})", global.MovieFolderNameFormat);
        }
    }
}
