using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Shell;
using System.Windows.Threading;
using Movie = MediaScout.GUITypes.Movie;
using MediaScout.MetadataService.TMDB.v3;
using MediaScout.MetadataService.TMDB.v3.Model;
using MediaScout.Tests.Support;
using MediaScout.ViewModels.Dialogs;
using Xunit;

namespace MediaScout.Tests
{
    // Process All's match-finding pass: one search per movie, with progress, pause and stop - no window involved.
    public class ProcessAllMoviesViewModelTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "MediaScoutProcessAll_" + Guid.NewGuid().ToString("N"));

        public ProcessAllMoviesViewModelTests() => Directory.CreateDirectory(_root);

        public void Dispose()
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }

        private static ITMDBMetadataService Tmdb(params string[] titles) =>
            FakeService.Create<ITMDBMetadataService>((nameof(ITMDBMetadataService.SearchMovieAsync), Task.FromResult(new Page<MovieSummary>
            {
                Results = titles.Select((title, i) => new MovieSummary { Id = i + 1, Title = title }).ToList(),
            })));

        private ObservableCollection<Movie> Movies(params (string Name, bool Unsorted)[] movies) =>
            [.. movies.Select(m =>
            {
                string folder = Path.Combine(_root, m.Name);
                Directory.CreateDirectory(folder);
                return new Movie(folder, m.Name, m.Unsorted);
            })];

        private static ProcessAllMoviesViewModel Create(ObservableCollection<Movie> movies, ITMDBMetadataService? tmdb = null) =>
            new(movies, "en", tmdb ?? Tmdb("Heat"), Dispatcher.CurrentDispatcher);

        [Fact]
        public async Task Loading_FindsAMatchForEachMovie_AndThenOffersProcess()
        {
            ProcessAllMoviesViewModel vm = Create(Movies(("Heat (1995)", false), ("Alien (1979)", false)));
            Assert.True(vm.IsLoading);
            Assert.False(vm.CanProcess);

            await vm.LoadAsync();

            Assert.Equal(2, vm.MovieSearchList.Count);
            Assert.Equal(["Heat (1995)", "Alien (1979)"], vm.MovieSearchList.Select(m => m.Movie.Name));
            Assert.False(vm.IsLoading);
            Assert.True(vm.CanProcess);
            Assert.False(vm.CanStop);
            Assert.True(vm.ResultsEnabled);
        }

        [Fact]
        public async Task Loading_ReportsProgressAsItGoes()
        {
            ProcessAllMoviesViewModel vm = Create(Movies(("Heat (1995)", false), ("Alien (1979)", false)));
            List<string?> texts = [];
            vm.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(vm.LoadingText))
                {
                    texts.Add(vm.LoadingText);
                }
            };

            await vm.LoadAsync();

            Assert.Equal(["Loading (1/2)", "Loading (2/2)"], texts);
            Assert.Equal(1.0, vm.ProgressValue);
            Assert.Equal(2, vm.MaxValue);
        }

        [Fact]
        public async Task AnUnsortedBucket_IsCountedButNotSearched()
        {
            ProcessAllMoviesViewModel vm = Create(Movies(("Heat (1995)", false), ("Unsorted Movie Files", true)));

            await vm.LoadAsync();

            Assert.Single(vm.MovieSearchList);
            Assert.Equal(2, vm.CurrentValue);
        }

        [Fact]
        public async Task StoppingBeforeAnythingIsFound_LeavesNothingToProcess()
        {
            ProcessAllMoviesViewModel vm = Create(Movies(("Heat (1995)", false)));

            vm.StopCommand.Execute(null);
            await vm.LoadAsync();

            Assert.Empty(vm.MovieSearchList);
            Assert.False(vm.IsLoading);
            Assert.False(vm.CanProcess);
        }

        [Fact]
        public async Task StoppingPartWay_KeepsWhatWasFound()
        {
            ObservableCollection<Movie> movies = Movies(("Heat (1995)", false), ("Alien (1979)", false), ("Se7en (1995)", false));
            ProcessAllMoviesViewModel vm = null!;
            vm = Create(movies);
            vm.MovieSearchList.CollectionChanged += (_, _) =>
            {
                if (vm.MovieSearchList.Count == 2)
                {
                    vm.StopCommand.Execute(null);
                }
            };

            await vm.LoadAsync();

            Assert.Equal(2, vm.MovieSearchList.Count);
            Assert.False(vm.IsLoading);
            Assert.True(vm.CanProcess);
        }

        [Fact]
        public void PausingHoldsTheLookup_AndResumingReleasesIt()
        {
            ProcessAllMoviesViewModel vm = Create(Movies(("Heat (1995)", false)));

            vm.TogglePauseCommand.Execute(null);
            Assert.True(vm.IsPaused);
            Assert.Equal(TaskbarItemProgressState.Paused, vm.ProgressState);

            vm.TogglePauseCommand.Execute(null);
            Assert.False(vm.IsPaused);
            Assert.Equal(TaskbarItemProgressState.Normal, vm.ProgressState);
        }

        [Fact]
        public async Task PausingAfterLoadingHasFinished_DoesNothing()
        {
            ProcessAllMoviesViewModel vm = Create(Movies(("Heat (1995)", false)));
            await vm.LoadAsync();

            vm.TogglePauseCommand.Execute(null);

            Assert.False(vm.IsPaused);
        }

        [Fact]
        public async Task SearchingAgain_ReplacesThatRowsChoices()
        {
            ProcessAllMoviesViewModel vm = Create(Movies(("Heat (1995)", false)), Tmdb("Heat", "Heat (2023)"));
            await vm.LoadAsync();
            MoviesSearch row = vm.MovieSearchList[0];

            await vm.SearchAsync(row, "heat 2023");

            Assert.Equal(2, row.SearchResults.Length);
        }

        [Fact]
        public async Task Process_AcceptsTheDialog()
        {
            ProcessAllMoviesViewModel vm = Create(Movies(("Heat (1995)", false)));
            await vm.LoadAsync();
            List<bool?> closed = [];
            vm.CloseRequested += closed.Add;

            vm.ProcessCommand.Execute(null);

            Assert.Equal([true], closed);
        }
    }
}
