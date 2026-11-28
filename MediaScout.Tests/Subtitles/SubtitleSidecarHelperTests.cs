using System;
using System.IO;
using System.Linq;
using MediaScout.Enums;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    public class SubtitleSidecarHelperTests : IDisposable
    {
        private readonly string _tempDirectory = Path.Combine(Path.GetTempPath(), "MediaScoutTests", Guid.NewGuid().ToString());

        public SubtitleSidecarHelperTests()
        {
            Directory.CreateDirectory(_tempDirectory);
        }

        public void Dispose()
        {
            if (Directory.Exists(_tempDirectory))
            {
                Directory.Delete(_tempDirectory, recursive: true);
            }
        }

        [Theory]
        // Real, observed OpenSubtitles file_name values - a release-name string with no genuine file
        // extension. Path.GetExtension alone would return ".x264-SPARKS"/".AAC-RARBG"/etc. here - the
        // exact bug reported live (see the External Subtitle Download Support plan).
        [InlineData("We.the.Millers.2013.BluRay.x264-SPARKS", ".srt")]
        [InlineData("We.the.Millers.2013.WEB-DL.AAC-RARBG", ".srt")]
        [InlineData(null, ".srt")]
        [InlineData("", ".srt")]
        public void ResolveDownloadExtension_SourceHasNoRecognizedExtension_FallsBackToDefault(string? sourceFileName, string expected)
        {
            Assert.Equal(expected, SubtitleSidecarHelper.ResolveDownloadExtension(sourceFileName, [".sub", ".idx", ".srt"]));
        }

        [Theory]
        [InlineData("the.matrix.1999.srt", ".srt")]
        [InlineData("the.matrix.1999.SRT", ".SRT")]
        [InlineData("the.matrix.1999.sub", ".sub")]
        public void ResolveDownloadExtension_SourceHasRecognizedExtension_UsesIt(string sourceFileName, string expected)
        {
            Assert.Equal(expected, SubtitleSidecarHelper.ResolveDownloadExtension(sourceFileName, [".sub", ".idx", ".srt"]));
        }

        [Fact]
        public void ResolveDownloadExtension_CustomDefault_UsesItOnFallback()
        {
            Assert.Equal(".vtt", SubtitleSidecarHelper.ResolveDownloadExtension("We.the.Millers.2013.x264-SPARKS", [".srt"], defaultExtension: ".vtt"));
        }

        [Theory]
        [InlineData("NextToVideo", SubtitleStorageLocation.NextToVideo)]
        [InlineData("CustomFolder", SubtitleStorageLocation.CustomFolder)]
        [InlineData(null, SubtitleStorageLocation.NextToVideo)]
        [InlineData("", SubtitleStorageLocation.NextToVideo)]
        [InlineData("SomethingUnrecognized", SubtitleStorageLocation.NextToVideo)]
        public void ParseStorageLocation_ParsesOrFallsBackToNextToVideo(string? stored, SubtitleStorageLocation expected)
        {
            Assert.Equal(expected, SubtitleSidecarHelper.ParseStorageLocation(stored));
        }

        [Fact]
        public void ResolveSidecarDirectory_NextToVideo_ReturnsVideoDirectory()
        {
            string result = SubtitleSidecarHelper.ResolveSidecarDirectory(@"C:\Movies\Foo", SubtitleStorageLocation.NextToVideo, @"C:\Subs");

            Assert.Equal(@"C:\Movies\Foo", result);
        }

        [Fact]
        public void ResolveSidecarDirectory_CustomFolderConfigured_ReturnsCustomFolder()
        {
            string result = SubtitleSidecarHelper.ResolveSidecarDirectory(@"C:\Movies\Foo", SubtitleStorageLocation.CustomFolder, @"C:\Subs");

            Assert.Equal(@"C:\Subs", result);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void ResolveSidecarDirectory_CustomFolderNotConfigured_FallsBackToVideoDirectory(string? customFolder)
        {
            string result = SubtitleSidecarHelper.ResolveSidecarDirectory(@"C:\Movies\Foo", SubtitleStorageLocation.CustomFolder, customFolder);

            Assert.Equal(@"C:\Movies\Foo", result);
        }

        [Theory]
        [InlineData(SubtitleStorageLocation.CustomFolder, @"C:\Subs", true)]
        [InlineData(SubtitleStorageLocation.CustomFolder, null, false)]
        [InlineData(SubtitleStorageLocation.CustomFolder, "", false)]
        [InlineData(SubtitleStorageLocation.CustomFolder, "   ", false)]
        [InlineData(SubtitleStorageLocation.NextToVideo, @"C:\Subs", false)]
        public void IsUsingCustomFolder_MatchesResolveSidecarDirectoryFallbackBehavior(SubtitleStorageLocation location, string? customFolder, bool expected)
        {
            // Regression guard for a real bug found live: code that checked SubtitleStorageLocation
            // alone (without checking whether a folder was actually configured) wrote a shared-folder
            // collision-index file into what ResolveSidecarDirectory had actually fallen back to as an
            // ordinary next-to-video location - this must stay in lockstep with that method's own
            // fallback condition.
            Assert.Equal(expected, SubtitleSidecarHelper.IsUsingCustomFolder(location, customFolder));
        }

        [Theory]
        [InlineData("en", SubtitleVariant.Full, "Movie.en.srt")]
        [InlineData("en", SubtitleVariant.Forced, "Movie.en.forced.srt")]
        [InlineData("en", SubtitleVariant.Sdh, "Movie.en.sdh.srt")]
        [InlineData(null, SubtitleVariant.Full, "Movie.srt")]
        public void BuildFileName_ProducesPlayerRecognizedNamingConvention(string? languageCode, SubtitleVariant variant, string expected)
        {
            string result = SubtitleSidecarHelper.BuildFileName("Movie", languageCode, variant, ".srt");

            Assert.Equal(expected, result);
        }

        [Fact]
        public void EnumerateExistingSidecars_FindsLegacyFlatAndTaggedSidecars_ButNotUnrelatedFiles()
        {
            File.WriteAllText(Path.Combine(_tempDirectory, "Movie.srt"), "");
            File.WriteAllText(Path.Combine(_tempDirectory, "Movie.en.forced.srt"), "");
            File.WriteAllText(Path.Combine(_tempDirectory, "Movie.fr.srt"), "");
            File.WriteAllText(Path.Combine(_tempDirectory, "Movie 2.srt"), ""); // must NOT match "Movie"
            File.WriteAllText(Path.Combine(_tempDirectory, "Movie.nfo"), ""); // wrong extension

            var matches = SubtitleSidecarHelper.EnumerateExistingSidecars(_tempDirectory, "Movie", [".sub", ".idx", ".srt"])
               .Select(f => f.Name)
               .OrderBy(n => n)
               .ToList();

            Assert.Equal(["Movie.en.forced.srt", "Movie.fr.srt", "Movie.srt"], matches);
        }

        [Fact]
        public void EnumerateExistingSidecars_MissingDirectory_ReturnsEmpty()
        {
            var matches = SubtitleSidecarHelper.EnumerateExistingSidecars(Path.Combine(_tempDirectory, "DoesNotExist"), "Movie", [".srt"]);

            Assert.Empty(matches);
        }

        [Fact]
        public void ComputeRenamedSidecars_PreservesLanguageAndVariantTail()
        {
            File.WriteAllText(Path.Combine(_tempDirectory, "OldName.srt"), "");
            File.WriteAllText(Path.Combine(_tempDirectory, "OldName.en.forced.srt"), "");

            var renamed = SubtitleSidecarHelper.ComputeRenamedSidecars(_tempDirectory, "OldName", "NewName", [".srt"])
               .Select(r => r.DestinationFileName)
               .OrderBy(n => n)
               .ToList();

            Assert.Equal(["NewName.en.forced.srt", "NewName.srt"], renamed);
        }

        [Fact]
        public void ComputeMovedSidecars_KeepsExistingFileNameUnchanged()
        {
            // Regression guard for the pre-existing bug where a move recomputed the destination name
            // from the VIDEO's own file name (including its extension) instead of the sidecar's own
            // name, producing e.g. "Movie.mkv.srt" instead of "Movie.srt".
            File.WriteAllText(Path.Combine(_tempDirectory, "Movie.en.forced.srt"), "");

            var moved = SubtitleSidecarHelper.ComputeMovedSidecars(_tempDirectory, "Movie", [".srt"]).ToList();

            var single = Assert.Single(moved);
            Assert.Equal("Movie.en.forced.srt", single.DestinationFileName);
        }

        [Fact]
        public void ParseSidecarLanguageTag_PlainLegacySidecar_ReturnsNull()
        {
            Assert.Null(SubtitleSidecarHelper.ParseSidecarLanguageTag("Movie.srt", "Movie"));
        }

        [Theory]
        [InlineData("Movie.en.srt", "en", false, false)]
        [InlineData("Movie.en.forced.srt", "en", true, false)]
        [InlineData("Movie.en.sdh.srt", "en", false, true)]
        [InlineData("Movie.fr.srt", "fr", false, false)]
        public void ParseSidecarLanguageTag_TaggedSidecar_ExtractsLanguageForcedAndSdh(string fileName, string expectedLanguage, bool expectedForced, bool expectedSdh)
        {
            var tag = SubtitleSidecarHelper.ParseSidecarLanguageTag(fileName, "Movie");

            Assert.NotNull(tag);
            Assert.Equal(expectedLanguage, tag!.Value.Language);
            Assert.Equal(expectedForced, tag.Value.Forced);
            Assert.Equal(expectedSdh, tag.Value.Sdh);
        }

        [Fact]
        public void GetExternalSubtitleLanguageTags_NextToVideo_ReturnsTaggedFilesOnlySkippingLegacyPlain()
        {
            File.WriteAllText(Path.Combine(_tempDirectory, "Movie.srt"), "");
            File.WriteAllText(Path.Combine(_tempDirectory, "Movie.en.srt"), "");
            File.WriteAllText(Path.Combine(_tempDirectory, "Movie.fr.forced.srt"), "");
            File.WriteAllText(Path.Combine(_tempDirectory, "Movie.de.sdh.srt"), "");

            var tags = SubtitleSidecarHelper.GetExternalSubtitleLanguageTags(
               Path.Combine(_tempDirectory, "Movie.mkv"), [".srt"], SubtitleStorageLocation.NextToVideo, customSubtitleFolder: null);

            Assert.Equal(3, tags.Count);
            Assert.Contains(tags, t => t.Language == "en" && !t.Forced && !t.Sdh);
            Assert.Contains(tags, t => t.Language == "fr" && t.Forced && !t.Sdh);
            Assert.Contains(tags, t => t.Language == "de" && !t.Forced && t.Sdh);
        }

        [Fact]
        public void GetExternalSubtitleLanguageTags_CustomFolder_ResolvesToConfiguredFolder()
        {
            string customFolder = Path.Combine(_tempDirectory, "CustomSubs");
            Directory.CreateDirectory(customFolder);
            File.WriteAllText(Path.Combine(customFolder, "Movie.en.srt"), "");

            var tags = SubtitleSidecarHelper.GetExternalSubtitleLanguageTags(
               Path.Combine(_tempDirectory, "Movie.mkv"), [".srt"], SubtitleStorageLocation.CustomFolder, customFolder);

            var single = Assert.Single(tags);
            Assert.Equal("en", single.Language);
        }
    }
}
