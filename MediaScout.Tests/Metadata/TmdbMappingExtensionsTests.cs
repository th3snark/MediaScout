using MediaScout.MetadataService.TMDB.v3.Model;
using MediaScout.MetadataMapping;
using Xunit;

namespace MediaScout.Tests
{
    public class TmdbMappingExtensionsTests
    {
        [Fact]
        public void ToMovieXmlArray_FromMovie_WrapsSingleResult()
        {
            var movie = new Movie { Id = 13, Title = "Forrest Gump", OriginalTitle = "Forrest Gump" };

            var results = movie.ToMovieXmlArray();

            var movieXML = Assert.Single(results);
            Assert.Equal("13", movieXML.ID);
            Assert.Equal("Forrest Gump", movieXML.Title);
        }

        [Fact]
        public void ToMovieXmlArray_LocalizedTitleDiffersFromOriginal_PrefersLocalizedTitle()
        {
            // TMDB's Title is already localized-with-server-side-fallback for the requested
            // language; OriginalTitle always ignores the language param and stays in the film's
            // native language. MovieXML.OriginalTitle (serialized as <LocalTitle> in the NFO,
            // and shown as Title throughout the app) must prefer the localized Title.
            var movie = new Movie { Id = 79, Title = "The Diving Bell and the Butterfly", OriginalTitle = "Le Scaphandre et le Papillon" };

            var results = movie.ToMovieXmlArray();

            var movieXML = Assert.Single(results);
            Assert.Equal("The Diving Bell and the Butterfly", movieXML.Title);
        }

        [Fact]
        public void ToMovieXml_AlternativeTitles_ExcludesOriginalTitleAndDedupes()
        {
            var movie = new Movie
            {
                Id = 603,
                Title = "The Matrix",
                OriginalTitle = "The Matrix",
                AlternativeTitles =
                [
                    new() { ISO_3166_1 = "FR", Title = "Matrix" },
                    new() { ISO_3166_1 = "US", Title = "The Matrix" }, // duplicate of the chosen title - excluded
                    new() { ISO_3166_1 = "GB", Title = "matrix" }, // case-insensitive duplicate of the FR entry - deduped
                ],
            };

            var movieXML = movie.ToMovieXml();

            var alternativeTitle = Assert.Single(movieXML.AlternativeTitles);
            Assert.Equal("Matrix (FR)", alternativeTitle);
        }

        [Fact]
        public void ToPosterArray_OrdersByPreferredLanguageThenNullThenVoteAverage()
        {
            var movieImages = new MovieImages
            {
                Posters =
                [
                    new() { Iso639_1 = "fr", VoteAverage = 9.0 },
                    new() { Iso639_1 = null, VoteAverage = 3.0 },
                    new() { Iso639_1 = "en", VoteAverage = 1.0 },
                    new() { Iso639_1 = null, VoteAverage = 7.0 },
                ],
            };

            var posters = movieImages.ToPosterArray(backdrop: false, preferredLanguage: "en");

            Assert.NotNull(posters);
            Assert.Equal("en", posters[0].Language);
            Assert.Null(posters[1].Language);
            Assert.Equal(7.0, posters[1].Score);
            Assert.Null(posters[2].Language);
            Assert.Equal(3.0, posters[2].Score);
            Assert.Equal("fr", posters[3].Language);
        }

        [Fact]
        public void ToPersonList_MapsCastAsActorsAndCrewAsCrewWithTrimmedRoles()
        {
            var credits = new Credits
            {
                Cast = [new CastMember { Id = 1, Name = "Lead Actor", Character = " Hero " }],
                Crew = [new CrewMember { Id = 2, Name = "Director Name", Job = " Director " }],
            };

            var people = credits.ToPersonList();

            Assert.Collection(people,
                p => { Assert.Equal("Actor", p.Type); Assert.Equal("Hero", p.Role); },
                p => { Assert.Equal("Crew", p.Type); Assert.Equal("Director", p.Role); });
        }

        [Fact]
        public void ToCrewPersonList_FlattensOneRowPerJob()
        {
            // TMDB's aggregate_credits groups jobs under one person - one PersonXML per (person, job)
            // is deliberate, matching movie credits' one-row-per-credit shape (see the comment on
            // ToCrewPersonList) so role-exact-match lookups (e.g. "Director") pick up every job.
            var credits = new AggregateCredits
            {
                Crew =
                [
                    new AggregateCrewMember
                    {
                        Id = 7,
                        Name = "Jon Spaihts",
                        Jobs = [new AggregateCrewJob { Job = "Writer" }, new AggregateCrewJob { Job = "Story" }],
                    },
                ],
            };

            var people = credits.ToCrewPersonList();

            Assert.Collection(people,
                p => { Assert.Equal("7", p.ID); Assert.Equal("Jon Spaihts", p.Name); Assert.Equal("Writer", p.Role); },
                p => { Assert.Equal("7", p.ID); Assert.Equal("Jon Spaihts", p.Name); Assert.Equal("Story", p.Role); });
        }

        [Fact]
        public void ToCrewPersonList_SkipsCrewMemberWithNoJobs()
        {
            var credits = new AggregateCredits
            {
                Crew = [new AggregateCrewMember { Id = 1, Name = "No Jobs", Jobs = null! }],
            };

            var people = credits.ToCrewPersonList();

            Assert.Empty(people);
        }

        [Fact]
        public void ToCrewPersonList_NullCredits_ReturnsEmptyList()
        {
            var people = ((AggregateCredits?)null)!.ToCrewPersonList();

            Assert.Empty(people);
        }
    }
}
