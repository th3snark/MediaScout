using System.Collections.Generic;
using System.Linq;
using MediaScout.Helpers;
using MediaScout.Models.XML;
using Xunit;

namespace MediaScout.Tests
{
    public class ListHelperTests
    {
        [Fact]
        public void BuildStringFromGenreEnumerable_NullOrEmpty_ReturnsEmptyString()
        {
            Assert.Equal(string.Empty, ListHelper.BuildStringFromGenreEnumerable(null));
            Assert.Equal(string.Empty, ListHelper.BuildStringFromGenreEnumerable([]));
        }

        [Fact]
        public void BuildStringFromGenreEnumerable_JoinsAndWrapsInPipes()
        {
            List<GenreXML> genres = [new() { Name = "Action" }, new() { Name = "Sci-Fi" }];

            string result = ListHelper.BuildStringFromGenreEnumerable(genres);

            Assert.Equal("|Action||Sci-Fi|", result);
        }

        [Fact]
        public void BuildGenreArrayFromString_NullOrEmpty_ReturnsEmptyCollection()
        {
            Assert.Empty(ListHelper.BuildGenreArrayFromString(null));
            Assert.Empty(ListHelper.BuildGenreArrayFromString(string.Empty));
        }

        [Fact]
        public void BuildGenreArrayFromString_RoundTripsPipeDelimitedOutput()
        {
            var genres = ListHelper.BuildGenreArrayFromString("|Action||Sci-Fi|");

            Assert.Collection(genres,
                g => Assert.Equal("Action", g.Name),
                g => Assert.Equal("Sci-Fi", g.Name));
        }

        [Fact]
        public void BuildGenreArrayFromString_PrefersPipeDelimiterEvenWhenCommaAlsoPresent()
        {
            // TVDB-sourced strings have historically used '/' or ',' - '|' must still win when
            // (unusually) present alongside one of those, since it's this app's own delimiter.
            var genres = ListHelper.BuildGenreArrayFromString("Action, Adventure|Sci-Fi");

            Assert.Collection(genres,
                g => Assert.Equal("Action, Adventure", g.Name),
                g => Assert.Equal("Sci-Fi", g.Name));
        }

        [Fact]
        public void BuildGenreArrayFromString_PrefersSlashDelimiterOverComma()
        {
            var genres = ListHelper.BuildGenreArrayFromString("Action/Adventure, Sci-Fi");

            Assert.Collection(genres,
                g => Assert.Equal("Action", g.Name),
                g => Assert.Equal("Adventure, Sci-Fi", g.Name));
        }

        [Fact]
        public void BuildGenreArrayFromString_FallsBackToCommaAndTrimsWhitespace()
        {
            var genres = ListHelper.BuildGenreArrayFromString("Action, Adventure , Sci-Fi");

            Assert.Collection(genres,
                g => Assert.Equal("Action", g.Name),
                g => Assert.Equal("Adventure", g.Name),
                g => Assert.Equal("Sci-Fi", g.Name));
        }

        [Fact]
        public void BuildStudioArrayFromString_RoundTripsPipeDelimitedOutput()
        {
            List<StudioXML> studios = [new() { Name = "Warner Bros." }, new() { Name = "Legendary" }];
            string built = ListHelper.BuildStringFromStudioEnumerable(studios);

            var roundTripped = ListHelper.BuildStudioArrayFromString(built);

            Assert.Collection(roundTripped,
                s => Assert.Equal("Warner Bros.", s.Name),
                s => Assert.Equal("Legendary", s.Name));
        }

        [Fact]
        public void BuildStringFromPersonEnumerable_FiltersToCrewWithMatchingRoleOnly()
        {
            List<PersonXML> people =
            [
                new() { Type = "Crew", Role = "Director", Name = "Denis Villeneuve" },
                new() { Type = "Crew", Role = "Writer", Name = "Jon Spaihts" },
                new() { Type = "Actor", Role = "Director", Name = "Someone Miscategorized" },
            ];

            string result = ListHelper.BuildStringFromPersonEnumerable(people, "Director");

            Assert.Equal("|Denis Villeneuve|", result);
        }

        [Fact]
        public void BuildStringFromPersonEnumerable_NoMatches_ReturnsEmptyPipes()
        {
            List<PersonXML> people = [new() { Type = "Crew", Role = "Writer", Name = "Jon Spaihts" }];

            string result = ListHelper.BuildStringFromPersonEnumerable(people, "Director");

            Assert.Equal("||", result);
        }

        [Fact]
        public void DistinctByPerson_CollapsesMultipleJobsForSamePersonByID()
        {
            // Mirrors ToCrewPersonList's one-row-per-job fan-out (same ID repeated with a different
            // Role each time) - display/thumbnail call sites need this collapsed back to one entry.
            List<PersonXML> people =
            [
                new() { ID = "42", Type = "Crew", Role = "Writer", Name = "Jon Spaihts" },
                new() { ID = "42", Type = "Crew", Role = "Story", Name = "Jon Spaihts" },
            ];

            var distinct = ListHelper.DistinctByPerson(people);

            var person = Assert.Single(distinct);
            Assert.Equal("Writer", person.Role);
        }

        [Fact]
        public void DistinctByPerson_FallsBackToNameWhenIDMissing()
        {
            List<PersonXML> people =
            [
                new() { ID = null, Type = "Actor", Name = "Same Name" },
                new() { ID = null, Type = "Actor", Name = "Same Name" },
                new() { ID = null, Type = "Actor", Name = "Different Name" },
            ];

            var distinct = ListHelper.DistinctByPerson(people);

            Assert.Equal(2, distinct.Count());
        }

        [Fact]
        public void DistinctByPerson_ScopesDeduplicationPerType()
        {
            // A same-named Actor and Crew entry must never merge into one row.
            List<PersonXML> people =
            [
                new() { ID = null, Type = "Actor", Name = "Jordan Peele" },
                new() { ID = null, Type = "Crew", Name = "Jordan Peele" },
            ];

            var distinct = ListHelper.DistinctByPerson(people);

            Assert.Equal(2, distinct.Count());
        }

        [Fact]
        public void DistinctByPerson_Null_ReturnsEmpty()
        {
            Assert.Empty(ListHelper.DistinctByPerson(null));
        }

        [Theory]
        [InlineData(true, true, "Cast/Crew")]
        [InlineData(true, false, "Cast")]
        [InlineData(false, true, "Crew")]
        [InlineData(false, false, "Cast")]
        public void BuildPersonTypesLabel_ReturnsExpectedLabel(bool includeCast, bool includeCrew, string expected)
        {
            Assert.Equal(expected, ListHelper.BuildPersonTypesLabel(includeCast, includeCrew));
        }

        [Fact]
        public void BuildStringFromCastEnumerable_IncludesActorsAndGuestsButExcludesCrew()
        {
            List<PersonXML> people =
            [
                new() { Type = "Actor", Name = "Lead Actor" },
                new() { Type = "Guest", Name = "Guest Star" },
                new() { Type = "Crew", Name = "Director" },
            ];

            string result = ListHelper.BuildStringFromCastEnumerable(people);

            Assert.Equal("|Lead Actor||Guest Star|", result);
        }
    }
}
