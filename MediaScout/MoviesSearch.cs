using CommunityToolkit.Mvvm.ComponentModel;
using MediaScout.GUITypes;
using MediaScout.Helpers;
using MediaScout.Models.XML;

namespace MediaScout
{
    /// <summary>
    /// One row of the Process All dialog: a movie, the search results found for it, and whether those results can be
    /// taken as they are (<see cref="NeedsAttention"/>) or the movie should be left out (<see cref="Skip"/>).
    /// </summary>
    public class MoviesSearch : ObservableObject
    {
        public MoviesSearch(Movie movie, MovieXML[] movieXMLArray)
        {
            Movie = movie;
            SearchResults = movieXMLArray;
        }

        public Movie Movie
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(Movie));
            }
        } = null!;

        /// <summary>The result chosen for the movie. Choosing one also lists its titles, so the user can pick one.</summary>
        public MovieXML? SelectedMovieXML
        {
            get;
            set
            {
                field = value;
                if (value != null)
                {
                    Titles = [value.Title!, .. value.AlternativeTitles];
                }

                SetAttentionAndSkip();
                OnPropertyChanged(nameof(SelectedMovieXML));
            }
        }

        public string[]? Titles
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(Titles));
            }
        }

        /// <summary>
        /// The results found for the movie. With several, the best match is put first and offered; with exactly one, it
        /// waits to be chosen like any other.
        /// </summary>
        public MovieXML[] SearchResults
        {
            get;
            set
            {
                field = value;
                if (value is { Length: > 0 })
                {
                    if (value.Length > 1)
                    {
                        SearchResultRanker.SetBestMatchOnTopInMovieResults(value, Movie, Movie.SearchTerm);
                        SelectedMovieXML = value[0];
                    }
                    else
                    {
                        SetAttentionAndSkip();
                    }

                    HasSearch = true;
                }
                else
                {
                    HasSearch = false;
                    SetAttentionAndSkip();
                }

                OnPropertyChanged(nameof(SearchResults));
            }
        } = null!;

        public bool HasSearch
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(HasSearch));
            }
        }

        public bool Skip
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(Skip));
            }
        }

        public bool NeedsAttention
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(NeedsAttention));
            }
        }

        /// <summary>
        /// A result can be used when there is a search, a chosen result, and that result has a title and a year. Anything
        /// else is skipped. Even a usable result needs a look when more than one came back.
        /// </summary>
        public void SetAttentionAndSkip()
        {
            bool usable = HasSearch && SearchResults.Length > 0 && SelectedMovieXML is { Title.Length: > 0, Year.Length: > 0 };

            NeedsAttention = !usable || SearchResults.Length > 1;
            Skip = !usable;
        }
    }
}
