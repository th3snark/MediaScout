using MediaScout.Helpers;
using MediaScout.Models.XML;
using Xunit;

namespace MediaScout.Tests
{
    public class TVShowMatchRankerTests
    {
        [Fact]
        public void TitleOrAliasEquals_MatchesOnTitle()
        {
            var tvShowXML = new TVShowXML { SeriesName = "Bron/Broen" };

            Assert.True(TVShowMatchRanker.TitleOrAliasEquals(tvShowXML, "Bron/Broen"));
        }

        [Fact]
        public void TitleOrAliasEquals_MatchesOnAlias_CaseInsensitive()
        {
            var tvShowXML = new TVShowXML { SeriesName = "Bron/Broen", Aliases = new[] { "The Bridge" } };

            Assert.True(TVShowMatchRanker.TitleOrAliasEquals(tvShowXML, "the bridge"));
        }

        [Fact]
        public void TitleOrAliasEquals_NoMatch_ReturnsFalse()
        {
            var tvShowXML = new TVShowXML { SeriesName = "Bron/Broen", Aliases = new[] { "The Bridge" } };

            Assert.False(TVShowMatchRanker.TitleOrAliasEquals(tvShowXML, "The Tunnel"));
        }

        [Fact]
        public void TitleOrAliasContains_MatchesSubstringOfAlias()
        {
            var tvShowXML = new TVShowXML { SeriesName = "Bron/Broen", Aliases = new[] { "The Bridge (2011)" } };

            Assert.True(TVShowMatchRanker.TitleOrAliasContains(tvShowXML, "The Bridge"));
        }

        [Fact]
        public void TitleOrAliasEquals_NullAliases_DoesNotThrowAndReturnsFalse()
        {
            var tvShowXML = new TVShowXML { SeriesName = "Bron/Broen" };

            Assert.False(TVShowMatchRanker.TitleOrAliasEquals(tvShowXML, "The Bridge"));
        }

        [Fact]
        public void TitleOrAliasContains_NullAliases_DoesNotThrowAndReturnsFalse()
        {
            var tvShowXML = new TVShowXML { SeriesName = "Bron/Broen" };

            Assert.False(TVShowMatchRanker.TitleOrAliasContains(tvShowXML, "Bridge"));
        }

        [Fact]
        public void TitleOrAliasEquals_TitleMatchIsCaseSensitive_UnlikeAliasMatch()
        {
            // Title comparison uses a plain "==" (case-sensitive) while alias comparison is
            // OrdinalIgnoreCase - this asymmetry is deliberate in TVShowMatchRanker, not a bug,
            // but worth pinning down since it's easy to "fix" by accident.
            var tvShowXML = new TVShowXML { SeriesName = "Bron/Broen" };

            Assert.False(TVShowMatchRanker.TitleOrAliasEquals(tvShowXML, "bron/broen"));
        }

        [Fact]
        public void TitleOrAliasContains_TitleMatchIsCaseSensitive_UnlikeAliasMatch()
        {
            var tvShowXML = new TVShowXML { SeriesName = "Bron/Broen" };

            Assert.False(TVShowMatchRanker.TitleOrAliasContains(tvShowXML, "bron"));
        }
    }
}
