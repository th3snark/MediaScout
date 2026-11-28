using System.Windows.Input;
using MediaScout.Enums;
using MediaScout.ViewModels;
using Xunit;

namespace MediaScout.Tests
{
    public class LibraryKeysTests
    {
        [Fact]
        public void CtrlEAsksForTheSearchBoxOnEveryView_AndEWithoutCtrlDoesNothing()
        {
            foreach (TVShowDetailView view in System.Enum.GetValues<TVShowDetailView>())
            {
                Assert.Equal(LibraryKeyAction.FocusSearch, LibraryKeys.ForTV(Key.E, true, view, false, false));
                Assert.Equal(LibraryKeyAction.None, LibraryKeys.ForTV(Key.E, false, view, true, true));
            }

            Assert.Equal(LibraryKeyAction.FocusSearch, LibraryKeys.ForMovies(Key.E, true, MovieDetailView.List, false));
            Assert.Equal(LibraryKeyAction.None, LibraryKeys.ForMovies(Key.E, false, MovieDetailView.Detail, true));
        }

        [Theory]
        [InlineData(TVShowDetailView.Detail, true, LibraryKeyAction.OpenSelected)]
        [InlineData(TVShowDetailView.Seasons, true, LibraryKeyAction.OpenSelected)]
        [InlineData(TVShowDetailView.Detail, false, LibraryKeyAction.None)]
        [InlineData(TVShowDetailView.Episodes, true, LibraryKeyAction.None)]
        [InlineData(TVShowDetailView.List, true, LibraryKeyAction.None)]
        public void EnterGoesDeeperOnlyFromAShowOrSeasonThatIsSelected(TVShowDetailView view, bool selected, LibraryKeyAction expected)
        {
            Assert.Equal(expected, LibraryKeys.ForTV(Key.Enter, false, view, selected, false));
        }

        [Theory]
        [InlineData(TVShowDetailView.Detail, true, LibraryKeyAction.StripSelected)]
        [InlineData(TVShowDetailView.Seasons, true, LibraryKeyAction.StripSelected)]
        [InlineData(TVShowDetailView.Seasons, false, LibraryKeyAction.None)]
        [InlineData(TVShowDetailView.Episodes, true, LibraryKeyAction.None)]
        public void DeleteStripsOnlyWhatIsSelectedOnAShowOrSeason(TVShowDetailView view, bool selected, LibraryKeyAction expected)
        {
            Assert.Equal(expected, LibraryKeys.ForTV(Key.Delete, false, view, false, selected));
        }

        [Theory]
        [InlineData(TVShowDetailView.Seasons, LibraryKeyAction.GoUp)]
        [InlineData(TVShowDetailView.Episodes, LibraryKeyAction.GoUp)]
        [InlineData(TVShowDetailView.Detail, LibraryKeyAction.None)]
        [InlineData(TVShowDetailView.List, LibraryKeyAction.None)]
        public void BackspaceGoesUpFromSeasonsAndEpisodes(TVShowDetailView view, LibraryKeyAction expected)
        {
            Assert.Equal(expected, LibraryKeys.ForTV(Key.Back, false, view, true, true));
        }

        [Theory]
        [InlineData(Key.Enter, MovieDetailView.Detail, true, LibraryKeyAction.OpenSelected)]
        [InlineData(Key.Enter, MovieDetailView.Detail, false, LibraryKeyAction.None)]
        [InlineData(Key.Enter, MovieDetailView.FileGallery, true, LibraryKeyAction.None)]
        [InlineData(Key.Delete, MovieDetailView.Detail, true, LibraryKeyAction.StripSelected)]
        [InlineData(Key.Delete, MovieDetailView.FileGallery, true, LibraryKeyAction.StripSelected)]
        [InlineData(Key.Delete, MovieDetailView.FileGallery, false, LibraryKeyAction.None)]
        [InlineData(Key.Delete, MovieDetailView.List, true, LibraryKeyAction.None)]
        [InlineData(Key.Back, MovieDetailView.FileGallery, false, LibraryKeyAction.GoUp)]
        [InlineData(Key.Back, MovieDetailView.Detail, true, LibraryKeyAction.None)]
        public void TheMovieKeysFollowTheViewAndTheSelection(Key key, MovieDetailView view, bool movieSelected, LibraryKeyAction expected)
        {
            Assert.Equal(expected, LibraryKeys.ForMovies(key, false, view, movieSelected));
        }
    }
}
