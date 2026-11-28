using MediaScout.MetadataService.TMDB.v3;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using Xunit;

namespace MediaScout.MetadataService.TMDB.Tests
{
    public class TMDBMetadataServiceTests
    {
        private const string ConfigurationJson = """
         {"images":{"base_url":"http://image.tmdb.org/t/p/","secure_base_url":"https://image.tmdb.org/t/p/","backdrop_sizes":["w300","original"],"logo_sizes":["w45","original"],"poster_sizes":["w92","original"],"profile_sizes":["w45","original"],"still_sizes":["w92","original"]},"change_keys":[]}
         """;

        private static (TMDBMetadataService Service, StubHttpMessageHandler Handler) CreateService(
           Func<HttpRequestMessage, HttpResponseMessage> responder,
           bool autoCompleteImagePaths = true,
           bool cacheEnabled = false,
           string? cacheDirectory = null,
           Func<HttpRequestMessage, HttpResponseMessage>? docsResponder = null,
           Action<StubHttpMessageHandler>? captureDocsHandler = null)
        {
            var handler = new StubHttpMessageHandler(responder);
            var client = new HttpClient(handler) { BaseAddress = new Uri("https://fake.tmdb.test/") };
            var resolvedCacheDirectory = cacheDirectory ?? Path.Combine(Path.GetTempPath(), "MediaScoutTests", Guid.NewGuid().ToString());
            var options = Options.Create(new TMDBMetadataServiceOptions
            {
                AutoCompleteImagePaths = autoCompleteImagePaths,
                CacheEnabled = cacheEnabled,
                CacheDirectory = resolvedCacheDirectory,
                SpecVersionCacheDirectory = resolvedCacheDirectory,
            });

            // None of the movie/TV-shaped tests below ever call GetLatestApiSpecVersionAsync, so the
            // default docs responder throws loudly if it's ever unexpectedly hit. Spec-version tests
            // (SpecVersionCheckTests.cs) pass their own docsResponder/captureDocsHandler.
            var docsHandler = new StubHttpMessageHandler(docsResponder ?? (_ => throw new InvalidOperationException("Docs client should not be called in this test.")));
            captureDocsHandler?.Invoke(docsHandler);
            var docsClient = new HttpClient(docsHandler);
            var httpClientFactory = new StubHttpClientFactory(name => name switch
            {
                "TMDBDocsClient" => docsClient,
                _ => throw new InvalidOperationException($"Unexpected HttpClient name: {name}"),
            });

            var service = new TMDBMetadataService(client, options, new TMDBMetadataServiceContext(), NullLogger<TMDBMetadataService>.Instance, httpClientFactory);
            return (service, handler);
        }

        private static HttpResponseMessage JsonResponse(string json) =>
           new(HttpStatusCode.OK)
           {
               Content = new StringContent(json, Encoding.UTF8, "application/json"),
           };

        private static Func<HttpRequestMessage, HttpResponseMessage> WithImageConfiguration(string json) =>
           request => request.RequestUri!.AbsolutePath == "/3/configuration" ? JsonResponse(ConfigurationJson) : JsonResponse(json);

        [Fact]
        public async System.Threading.Tasks.Task SearchMovieAsync_ReturnsPageOfMovies()
        {
            var (service, handler) = CreateService(WithImageConfiguration("""
            {"page":1,"total_results":1,"total_pages":1,"results":[{"adult":false,"backdrop_path":"/backdrop.jpg","genre_ids":[28],"id":603,"original_language":"en","original_title":"The Matrix","overview":"A hacker discovers reality is a simulation.","popularity":50.0,"poster_path":"/poster.jpg","release_date":"1999-03-30","title":"The Matrix","video":false,"vote_average":8.2,"vote_count":22000}]}
            """));

            var page = await service.SearchMovieAsync("The Matrix", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(1, page.TotalResults);
            var movie = Assert.Single(page.Results);
            Assert.Equal(603, movie.Id);
            Assert.Equal("The Matrix", movie.Title);
            Assert.Equal("https://image.tmdb.org/t/p/original/poster.jpg", movie.PosterPath);
            Assert.Equal("https://image.tmdb.org/t/p/original/backdrop.jpg", movie.BackdropPath);

            var request = Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath == "/3/search/movie");
            Assert.Contains("query=The Matrix", Uri.UnescapeDataString(request.RequestUri!.Query));
        }

        [Fact]
        public async System.Threading.Tasks.Task FindByExternalIdAsync_ReturnsTheMoviesAndShowsWithThatId()
        {
            var (service, handler) = CreateService(WithImageConfiguration("""
            {"movie_results":[{"adult":false,"backdrop_path":"/backdrop.jpg","genre_ids":[28],"id":603,"original_language":"en","original_title":"The Matrix","overview":"A hacker.","popularity":50.0,"poster_path":"/poster.jpg","release_date":"1999-03-30","title":"The Matrix","video":false,"vote_average":8.2,"vote_count":22000}],"person_results":[],"tv_results":[],"tv_episode_results":[],"tv_season_results":[]}
            """));

            var found = await service.FindByExternalIdAsync("tt0133093", "imdb_id", cancellationToken: TestContext.Current.CancellationToken);

            var movie = Assert.Single(found.MovieResults);
            Assert.Equal(603, movie.Id);
            Assert.Equal("The Matrix", movie.Title);
            Assert.Equal("https://image.tmdb.org/t/p/original/poster.jpg", movie.PosterPath);
            Assert.Empty(found.TVResults);

            var request = Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath == "/3/find/tt0133093");
            Assert.Contains("external_source=imdb_id", request.RequestUri!.Query);
        }

        [Fact]
        public async System.Threading.Tasks.Task FindByExternalIdAsync_WithNothingFound_ReturnsEmptyLists()
        {
            var (service, _) = CreateService(WithImageConfiguration("""{"movie_results":[],"tv_results":[]}"""));

            var found = await service.FindByExternalIdAsync("tt0000000", "imdb_id", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Empty(found.MovieResults);
            Assert.Empty(found.TVResults);
        }

        [Fact]
        public async System.Threading.Tasks.Task GetMovieByIdAsync_ReturnsMovie()
        {
            var (service, handler) = CreateService(WithImageConfiguration("""
            {"adult":false,"backdrop_path":"/backdrop.jpg","belongs_to_collection":null,"budget":63000000,"genres":[{"id":28,"name":"Action"}],"homepage":"https://example.test","id":603,"imdb_id":"tt0133093","original_language":"en","original_title":"The Matrix","overview":"A hacker discovers reality is a simulation.","popularity":50.0,"poster_path":"/poster.jpg","production_companies":[{"id":1,"logo_path":"/logo.jpg","name":"Warner Bros.","origin_country":"US"}],"production_countries":[],"release_date":"1999-03-30","revenue":463517383,"runtime":136,"spoken_languages":[],"status":"Released","tagline":"Welcome to the Real World","title":"The Matrix","video":false,"vote_average":8.2,"vote_count":22000}
            """));

            var movie = await service.GetMovieByIdAsync(603, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(603, movie.Id);
            Assert.Equal("The Matrix", movie.Title);
            Assert.Equal("tt0133093", movie.ImdbId);
            Assert.Equal("https://image.tmdb.org/t/p/original/poster.jpg", movie.PosterPath);
            Assert.Equal("https://image.tmdb.org/t/p/original/logo.jpg", movie.ProductionCompanies.Single().LogoPath);

            Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath == "/3/movie/603");
        }

        [Fact]
        public async System.Threading.Tasks.Task GetMovieByIdAsync_ReturnsAlternativeTitles()
        {
            var (service, handler) = CreateService(WithImageConfiguration("""
            {"adult":false,"alternative_titles":{"id":603,"titles":[{"iso_3166_1":"FR","title":"Matrix"},{"iso_3166_1":"JP","title":"マトリックス"}]},"backdrop_path":"/backdrop.jpg","belongs_to_collection":null,"budget":63000000,"genres":[],"homepage":"https://example.test","id":603,"imdb_id":"tt0133093","original_language":"en","original_title":"The Matrix","overview":"A hacker discovers reality is a simulation.","popularity":50.0,"poster_path":"/poster.jpg","production_companies":[],"production_countries":[],"release_date":"1999-03-30","revenue":463517383,"runtime":136,"spoken_languages":[],"status":"Released","tagline":"Welcome to the Real World","title":"The Matrix","video":false,"vote_average":8.2,"vote_count":22000}
            """));

            var movie = await service.GetMovieByIdAsync(603, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(2, movie.AlternativeTitles.Count());
            Assert.Contains(movie.AlternativeTitles, t => t.ISO_3166_1 == "FR" && t.Title == "Matrix");
            Assert.Contains(movie.AlternativeTitles, t => t.ISO_3166_1 == "JP" && t.Title == "マトリックス");

            var request = Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath == "/3/movie/603");
            Assert.Contains("append_to_response=alternative_titles", Uri.UnescapeDataString(request.RequestUri!.Query));
        }

        [Fact]
        public async System.Threading.Tasks.Task SearchTVShowAsync_ReturnsPageOfTVShows()
        {
            var (service, handler) = CreateService(WithImageConfiguration("""
            {"page":1,"total_results":1,"total_pages":1,"results":[{"backdrop_path":"/backdrop.jpg","first_air_date":"2010-01-01","genre_ids":[18],"id":1418,"name":"The Big Bang Theory","origin_country":["US"],"original_language":"en","original_name":"The Big Bang Theory","overview":"Scientists and their neighbor.","popularity":40.0,"poster_path":"/poster.jpg","vote_average":7.8,"vote_count":9000}]}
            """));

            var page = await service.SearchTVShowAsync("Big Bang Theory", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(1, page.TotalResults);
            var tvShow = Assert.Single(page.Results);
            Assert.Equal(1418, tvShow.Id);
            Assert.Equal("The Big Bang Theory", tvShow.Name);
            Assert.Equal("https://image.tmdb.org/t/p/original/poster.jpg", tvShow.PosterPath);

            Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath == "/3/search/tv");
        }

        [Fact]
        public async System.Threading.Tasks.Task GetTVShowByIdAsync_ReturnsTVShow()
        {
            var (service, handler) = CreateService(WithImageConfiguration("""
            {"backdrop_path":"/backdrop.jpg","created_by":[{"id":1,"credit_id":"abc","name":"Chuck Lorre","gender":2,"profile_path":"/creator.jpg"}],"episode_run_time":[22],"first_air_date":"2010-01-01","genres":[{"id":18,"name":"Drama"}],"homepage":"https://example.test","id":1418,"in_production":false,"languages":["en"],"last_air_date":"2019-05-16","last_episode_to_air":null,"name":"The Big Bang Theory","next_episode_to_air":null,"networks":[{"id":1,"logo_path":"/network.jpg","name":"CBS","origin_country":"US"}],"number_of_episodes":279,"number_of_seasons":12,"origin_country":["US"],"original_language":"en","original_name":"The Big Bang Theory","overview":"Scientists and their neighbor.","popularity":40.0,"poster_path":"/poster.jpg","production_companies":[],"seasons":[{"air_date":"2007-09-24","episode_count":17,"id":1,"name":"Season 1","overview":"","poster_path":"/season1.jpg","season_number":1}],"status":"Ended","type":"Scripted","vote_average":7.8,"vote_count":9000}
            """));

            var tvShow = await service.GetTVShowByIdAsync(1418, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(1418, tvShow.Id);
            Assert.Equal("The Big Bang Theory", tvShow.Name);
            Assert.Equal(12, tvShow.NumberOfSeasons);
            Assert.Equal("https://image.tmdb.org/t/p/original/poster.jpg", tvShow.PosterPath);
            Assert.Equal("https://image.tmdb.org/t/p/original/creator.jpg", tvShow.CreatedBy.Single().ProfilePath);
            Assert.Equal("https://image.tmdb.org/t/p/original/network.jpg", tvShow.Networks.Single().LogoPath);
            Assert.Equal("https://image.tmdb.org/t/p/original/season1.jpg", tvShow.Seasons.Single().PosterPath);

            Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath == "/3/tv/1418");
        }

        [Fact]
        public async System.Threading.Tasks.Task GetMovieByIdAsync_WhenAutoCompleteImagePathsDisabled_LeavesRawPaths()
        {
            var (service, handler) = CreateService(WithImageConfiguration("""
            {"adult":false,"backdrop_path":"/backdrop.jpg","belongs_to_collection":null,"budget":0,"genres":[],"homepage":"","id":603,"imdb_id":"tt0133093","original_language":"en","original_title":"The Matrix","overview":"","popularity":50.0,"poster_path":"/poster.jpg","production_companies":[],"production_countries":[],"revenue":0,"spoken_languages":[],"status":"Released","tagline":"","title":"The Matrix","video":false,"vote_average":8.2,"vote_count":22000}
            """), autoCompleteImagePaths: false);

            var movie = await service.GetMovieByIdAsync(603, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal("/poster.jpg", movie.PosterPath);
            Assert.Equal("/backdrop.jpg", movie.BackdropPath);
            Assert.DoesNotContain(handler.Requests, r => r.RequestUri!.AbsolutePath == "/3/configuration");
        }

        [Fact]
        public async System.Threading.Tasks.Task GetMovieByIdAsync_CachesImageConfiguration_AcrossMultipleCalls()
        {
            const string movieJson = """
            {"adult":false,"backdrop_path":"/backdrop.jpg","belongs_to_collection":null,"budget":0,"genres":[],"homepage":"","id":603,"imdb_id":"tt0133093","original_language":"en","original_title":"The Matrix","overview":"","popularity":50.0,"poster_path":"/poster.jpg","production_companies":[],"production_countries":[],"revenue":0,"spoken_languages":[],"status":"Released","tagline":"","title":"The Matrix","video":false,"vote_average":8.2,"vote_count":22000}
            """;
            var (service, handler) = CreateService(WithImageConfiguration(movieJson));

            await service.GetMovieByIdAsync(603, cancellationToken: TestContext.Current.CancellationToken);
            await service.GetMovieByIdAsync(603, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath == "/3/configuration");
        }

        [Fact]
        public async System.Threading.Tasks.Task GetMovieCreditsAsync_ReturnsCastAndCrew()
        {
            var (service, handler) = CreateService(WithImageConfiguration("""
            {"id":603,"cast":[{"id":6384,"name":"Keanu Reeves","character":"Neo","order":0,"profile_path":"/keanu.jpg"}],"crew":[{"id":9339,"name":"Lana Wachowski","department":"Directing","job":"Director","profile_path":"/lana.jpg"}]}
            """));

            var credits = await service.GetMovieCreditsAsync(603, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(603, credits.Id);
            var cast = Assert.Single(credits.Cast);
            Assert.Equal("Keanu Reeves", cast.Name);
            Assert.Equal("Neo", cast.Character);
            Assert.Equal("https://image.tmdb.org/t/p/original/keanu.jpg", cast.ProfilePath);
            var crew = Assert.Single(credits.Crew);
            Assert.Equal("Lana Wachowski", crew.Name);
            Assert.Equal("Director", crew.Job);
            Assert.Equal("https://image.tmdb.org/t/p/original/lana.jpg", crew.ProfilePath);

            Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath == "/3/movie/603/credits");
        }

        [Fact]
        public async System.Threading.Tasks.Task GetTvAggregateCreditsAsync_ReturnsCrewWithFlattenedJobs()
        {
            var (service, handler) = CreateService(WithImageConfiguration("""
            {"id":1396,"cast":[],"crew":[{"id":66633,"name":"Vince Gilligan","department":"Directing","profile_path":"/vince.jpg","jobs":[{"credit_id":"a","job":"Director","episode_count":5},{"credit_id":"b","job":"Writer","episode_count":6}]}]}
            """));

            var credits = await service.GetTvAggregateCreditsAsync(1396, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(1396, credits.Id);
            var crewMember = Assert.Single(credits.Crew);
            Assert.Equal("Vince Gilligan", crewMember.Name);
            Assert.Equal("Directing", crewMember.Department);
            Assert.Equal("https://image.tmdb.org/t/p/original/vince.jpg", crewMember.ProfilePath);
            Assert.Equal(2, crewMember.Jobs.Count());
            Assert.Contains(crewMember.Jobs, j => j.Job == "Director" && j.EpisodeCount == 5);
            Assert.Contains(crewMember.Jobs, j => j.Job == "Writer" && j.EpisodeCount == 6);

            Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath == "/3/tv/1396/aggregate_credits");
        }

        [Fact]
        public async System.Threading.Tasks.Task GetMovieImagesAsync_ReturnsPostersAndBackdrops()
        {
            var (service, handler) = CreateService(WithImageConfiguration("""
            {"id":603,"backdrops":[{"file_path":"/backdrop1.jpg","width":1920,"height":1080,"iso_639_1":null,"vote_average":5.4,"vote_count":12}],"posters":[{"file_path":"/poster1.jpg","width":500,"height":750,"iso_639_1":"en","vote_average":8.1,"vote_count":40}]}
            """));

            var images = await service.GetMovieImagesAsync(603, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(603, images.Id);
            var poster = Assert.Single(images.Posters);
            Assert.Equal("https://image.tmdb.org/t/p/original/poster1.jpg", poster.FilePath);
            Assert.Equal("en", poster.Iso639_1);
            Assert.Equal(8.1, poster.VoteAverage);
            Assert.Equal(40, poster.VoteCount);
            var backdrop = Assert.Single(images.Backdrops);
            Assert.Equal("https://image.tmdb.org/t/p/original/backdrop1.jpg", backdrop.FilePath);
            Assert.Null(backdrop.Iso639_1);
            Assert.Equal(5.4, backdrop.VoteAverage);
            Assert.Equal(12, backdrop.VoteCount);

            Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath == "/3/movie/603/images");
        }

        [Fact]
        public async System.Threading.Tasks.Task SearchPersonAsync_ReturnsPageOfPeople()
        {
            var (service, handler) = CreateService(WithImageConfiguration("""
            {"page":1,"total_results":1,"total_pages":1,"results":[{"id":6384,"name":"Keanu Reeves","gender":2,"profile_path":"/keanu.jpg"}]}
            """));

            var page = await service.SearchPersonAsync("Keanu Reeves", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(1, page.TotalResults);
            var person = Assert.Single(page.Results);
            Assert.Equal(6384, person.Id);
            Assert.Equal("Keanu Reeves", person.Name);
            Assert.Equal("https://image.tmdb.org/t/p/original/keanu.jpg", person.ProfilePath);

            Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath == "/3/search/person");
        }

        [Fact]
        public async System.Threading.Tasks.Task GetPersonByIdAsync_ReturnsPerson()
        {
            var (service, handler) = CreateService(WithImageConfiguration("""
            {"id":6384,"name":"Keanu Reeves","gender":2,"profile_path":"/keanu.jpg"}
            """));

            var person = await service.GetPersonByIdAsync(6384, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(6384, person.Id);
            Assert.Equal("Keanu Reeves", person.Name);
            Assert.Equal("https://image.tmdb.org/t/p/original/keanu.jpg", person.ProfilePath);

            Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath == "/3/person/6384");
        }

        [Fact]
        public async System.Threading.Tasks.Task GetMovieByIdAsync_CacheHit_DoesNotMakeSecondHttpCall()
        {
            const string movieJson = """
            {"adult":false,"backdrop_path":"/backdrop.jpg","belongs_to_collection":null,"budget":0,"genres":[],"homepage":"","id":603,"imdb_id":"tt0133093","original_language":"en","original_title":"The Matrix","overview":"","popularity":50.0,"poster_path":"/poster.jpg","production_companies":[],"production_countries":[],"revenue":0,"spoken_languages":[],"status":"Released","tagline":"","title":"The Matrix","video":false,"vote_average":8.2,"vote_count":22000}
            """;
            var (service, handler) = CreateService(WithImageConfiguration(movieJson), cacheEnabled: true);

            await service.GetMovieByIdAsync(603, cancellationToken: TestContext.Current.CancellationToken);
            await service.GetMovieByIdAsync(603, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath == "/3/movie/603");
        }

        [Fact]
        public async System.Threading.Tasks.Task GetMovieByIdAsync_CacheMiss_WritesFileAndOverwritesOnNextMiss()
        {
            const string firstMovieJson = """
            {"adult":false,"backdrop_path":"/backdrop.jpg","belongs_to_collection":null,"budget":0,"genres":[],"homepage":"","id":603,"imdb_id":"tt0133093","original_language":"en","original_title":"The Matrix","overview":"","popularity":50.0,"poster_path":"/poster.jpg","production_companies":[],"production_countries":[],"revenue":0,"spoken_languages":[],"status":"Released","tagline":"","title":"The Matrix","video":false,"vote_average":8.2,"vote_count":22000}
            """;
            const string secondMovieJson = """
            {"adult":false,"backdrop_path":"/backdrop2.jpg","belongs_to_collection":null,"budget":0,"genres":[],"homepage":"","id":603,"imdb_id":"tt0133093","original_language":"en","original_title":"The Matrix Reloaded","overview":"","popularity":50.0,"poster_path":"/poster2.jpg","production_companies":[],"production_countries":[],"revenue":0,"spoken_languages":[],"status":"Released","tagline":"","title":"The Matrix Reloaded","video":false,"vote_average":8.2,"vote_count":22000}
            """;
            var callCount = 0;
            var cacheDirectory = Path.Combine(Path.GetTempPath(), "MediaScoutTests", Guid.NewGuid().ToString());
            var (service, handler) = CreateService(request =>
            {
                if (request.RequestUri!.AbsolutePath == "/3/configuration") return JsonResponse(ConfigurationJson);
                callCount++;
                return JsonResponse(callCount == 1 ? firstMovieJson : secondMovieJson);
            }, cacheEnabled: true, cacheDirectory: cacheDirectory);

            var firstMovie = await service.GetMovieByIdAsync(603, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal("The Matrix", firstMovie.Title);

            var cacheFile = Path.Combine(cacheDirectory, "603.movie.default.json");
            Assert.True(File.Exists(cacheFile));
            File.SetLastWriteTimeUtc(cacheFile, DateTime.UtcNow - TimeSpan.FromDays(15));

            var secondMovie = await service.GetMovieByIdAsync(603, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(2, handler.Requests.Count(r => r.RequestUri!.AbsolutePath == "/3/movie/603"));
            Assert.Equal("The Matrix Reloaded", secondMovie.Title);
            Assert.Contains("The Matrix Reloaded", await File.ReadAllTextAsync(cacheFile, TestContext.Current.CancellationToken));
        }

        [Fact]
        public async System.Threading.Tasks.Task GetMovieByIdAsync_DifferentLanguage_IsNotServedFromOtherLanguagesCache()
        {
            const string movieJson = """
            {"adult":false,"backdrop_path":"/backdrop.jpg","belongs_to_collection":null,"budget":0,"genres":[],"homepage":"","id":603,"imdb_id":"tt0133093","original_language":"en","original_title":"The Matrix","overview":"","popularity":50.0,"poster_path":"/poster.jpg","production_companies":[],"production_countries":[],"revenue":0,"spoken_languages":[],"status":"Released","tagline":"","title":"The Matrix","video":false,"vote_average":8.2,"vote_count":22000}
            """;
            var (service, handler) = CreateService(WithImageConfiguration(movieJson), cacheEnabled: true);

            await service.GetMovieByIdAsync(603, "en", cancellationToken: TestContext.Current.CancellationToken);
            await service.GetMovieByIdAsync(603, "fr", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(2, handler.Requests.Count(r => r.RequestUri!.AbsolutePath == "/3/movie/603"));
        }

        [Fact]
        public async System.Threading.Tasks.Task GetMovieByIdAsync_WhenCacheDisabled_AlwaysMakesHttpCall()
        {
            const string movieJson = """
            {"adult":false,"backdrop_path":"/backdrop.jpg","belongs_to_collection":null,"budget":0,"genres":[],"homepage":"","id":603,"imdb_id":"tt0133093","original_language":"en","original_title":"The Matrix","overview":"","popularity":50.0,"poster_path":"/poster.jpg","production_companies":[],"production_countries":[],"revenue":0,"spoken_languages":[],"status":"Released","tagline":"","title":"The Matrix","video":false,"vote_average":8.2,"vote_count":22000}
            """;
            var (service, handler) = CreateService(WithImageConfiguration(movieJson), cacheEnabled: false);

            await service.GetMovieByIdAsync(603, cancellationToken: TestContext.Current.CancellationToken);
            await service.GetMovieByIdAsync(603, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(2, handler.Requests.Count(r => r.RequestUri!.AbsolutePath == "/3/movie/603"));
        }

        [Fact]
        public async System.Threading.Tasks.Task GetMovieCreditsAsync_CacheHit_DoesNotMakeSecondHttpCall()
        {
            const string creditsJson = """
            {"id":603,"cast":[{"id":6384,"name":"Keanu Reeves","character":"Neo","order":0,"profile_path":"/keanu.jpg"}],"crew":[]}
            """;
            var (service, handler) = CreateService(WithImageConfiguration(creditsJson), cacheEnabled: true);

            await service.GetMovieCreditsAsync(603, cancellationToken: TestContext.Current.CancellationToken);
            await service.GetMovieCreditsAsync(603, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath == "/3/movie/603/credits");
        }

        [Fact]
        public async System.Threading.Tasks.Task GetTvAggregateCreditsAsync_CacheHit_DoesNotMakeSecondHttpCall()
        {
            const string creditsJson = """
            {"id":1396,"cast":[],"crew":[{"id":66633,"name":"Vince Gilligan","department":"Directing","profile_path":"/vince.jpg","jobs":[{"credit_id":"a","job":"Director","episode_count":5}]}]}
            """;
            var (service, handler) = CreateService(WithImageConfiguration(creditsJson), cacheEnabled: true);

            await service.GetTvAggregateCreditsAsync(1396, cancellationToken: TestContext.Current.CancellationToken);
            await service.GetTvAggregateCreditsAsync(1396, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath == "/3/tv/1396/aggregate_credits");
        }

        [Fact]
        public async System.Threading.Tasks.Task GetMovieImagesAsync_CacheHit_DoesNotMakeSecondHttpCall()
        {
            const string imagesJson = """
            {"id":603,"backdrops":[],"posters":[{"file_path":"/poster1.jpg","width":500,"height":750,"iso_639_1":"en"}]}
            """;
            var (service, handler) = CreateService(WithImageConfiguration(imagesJson), cacheEnabled: true);

            await service.GetMovieImagesAsync(603, cancellationToken: TestContext.Current.CancellationToken);
            await service.GetMovieImagesAsync(603, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath == "/3/movie/603/images");
        }

        [Fact]
        public async System.Threading.Tasks.Task GetPersonImagesAsync_ReturnsProfiles()
        {
            var (service, handler) = CreateService(WithImageConfiguration("""
            {"id":6384,"profiles":[{"file_path":"/keanu2.jpg","width":300,"height":450}]}
            """));

            var images = await service.GetPersonImagesAsync(6384, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(6384, images.Id);
            var profile = Assert.Single(images.Profiles);
            Assert.Equal("https://image.tmdb.org/t/p/original/keanu2.jpg", profile.FilePath);

            Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath == "/3/person/6384/images");
        }
    }
}
