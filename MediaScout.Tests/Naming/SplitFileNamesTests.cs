using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    // A split-part token only counts when a sibling is the same name with a different token: a title that ends in "Part 2" is not a stack.
    public class SplitFileNamesTests
    {
        [Theory]
        [InlineData("Heat (1995) - part1", "Heat (1995) - part2", "part1")]
        [InlineData("Heat - pt1", "Heat - pt2", "pt1")]
        [InlineData("Heat - disc 1", "Heat - disc 2", "disc 1")]
        [InlineData("Heat - disk-1", "Heat - disk-2", "disk-1")]
        [InlineData("Heat - dvd1", "Heat - dvd2", "dvd1")]
        [InlineData("Heat - cd1", "Heat - cd2", "cd1")]
        [InlineData("Heat.CD1", "Heat.CD2", "CD1")]
        [InlineData("Heat part a", "Heat part b", "part a")]
        [InlineData("Heat_pt1", "Heat.pt2", "pt1")]
        [InlineData("Heat.Part.1", "Heat - Part 2", "Part.1")]
        public void ATokenWithASiblingPart_IsFoundAsWritten(string own, string sibling, string expected) =>
            Assert.Equal(expected, SplitFileNames.FindStackToken(own, [own, sibling]));

        [Fact]
        public void ATokenWithNoSibling_IsNotAStack()
        {
            // A real title that ends in "Part 2" on its own.
            Assert.Null(SplitFileNames.FindStackToken("Harry Potter and the Deathly Hallows - Part 2", ["Harry Potter and the Deathly Hallows - Part 2"]));
        }

        [Fact]
        public void ASiblingWithADifferentName_IsNotAStack()
        {
            Assert.Null(SplitFileNames.FindStackToken("Heat - part1", ["Heat - part1", "Alien - part2"]));
        }

        [Fact]
        public void ASiblingWithTheSameToken_IsADuplicate_NotAStack()
        {
            Assert.Null(SplitFileNames.FindStackToken("Heat - part1", ["Heat - part1", "Heat.part1"]));
        }

        [Fact]
        public void ATokenInsideAWord_IsIgnored()
        {
            Assert.Null(SplitFileNames.FindStackToken("Heat - apart1", ["Heat - apart1", "Heat - apart2"]));
            Assert.Null(SplitFileNames.FindStackToken("Heat - abcd1", ["Heat - abcd1", "Heat - abcd2"]));
        }

        [Fact]
        public void ANameWithNoToken_HasNone()
        {
            Assert.Null(SplitFileNames.FindStackToken("Heat (1995)", ["Heat (1995)", "Heat (1995) - 1080p"]));
        }

        // The title decides when a trailing "Part 2" is a title and when it is a split part; a real stack beside it overrides the title.
        [Theory]
        [InlineData("Heat - part1", "Heat", "part1")]
        [InlineData("Heat - Part 2", "Heat: Part 2", null)]
        [InlineData("Harry Potter and the Deathly Hallows - Part 2", "Harry Potter and the Deathly Hallows: Part 2", null)]
        [InlineData("Heat - part1", "Heat Part 2", "part1")]
        [InlineData("Heat (1995)", "Heat", null)]
        public void TheTitleSaysWhetherATrailingPartIsATitle(string fileBaseName, string title, string? expected)
        {
            using Support.ScoutHarness lib = new();
            string path = lib.File(fileBaseName + ".mkv");

            Assert.Equal(expected, SplitFileNames.FindSplitToken(new System.IO.FileInfo(path), [".mkv"], title));
        }

        [Fact]
        public void ARealStackBesideATitleThatEndsInThePart_IsStillAStack()
        {
            using Support.ScoutHarness lib = new();
            string path = lib.File("Deathly Hallows - Part 1.mkv");
            lib.File("Deathly Hallows - Part 2.mkv");

            Assert.Equal("Part 1", SplitFileNames.FindSplitToken(new System.IO.FileInfo(path), [".mkv"], "Deathly Hallows: Part 1"));
        }
    }
}
