using System.Collections.Generic;
using MediaScout.GUITypes;
using MediaScout.Models.XML;

namespace MediaScout.Helpers
{
    public static class SearchResultRanker
    {
        public static void SetBestMatchOnTopInMovieResults(object[]? results, Movie? movie, string? searchTerm)
        {
            if (results == null || results.Length == 0 || movie == null)
            {
                return;
            }

            searchTerm ??= string.Empty;

            int i = 0;
            bool found = false;
            int foundIndex = 0;

            if (movie.ID != null)
            {
                foreach (MovieXML movieXML in results)
                {
                    if (movie.ID == movieXML.ID)
                    {
                        foundIndex = i;
                        found = true;
                        break;
                    }
                    i++;
                }
            }
            else
            {
                if (movie.Year != null)
                {
                    List<int> SortedByYear = [];
                    foreach (MovieXML movieXML in results)
                    {
                        if (movieXML.Year != null)
                        {
                            if (movieXML.Year == movie.Year)
                            {
                                if (movieXML.Title == searchTerm)
                                {
                                    foundIndex = i;
                                    found = true;
                                    break;
                                }
                            }
                        }

                        if (movieXML.Title == searchTerm)
                        {
                            foundIndex = i;
                            found = true;
                        }

                        //Year not defined or no year and title match items
                        SortedByYear.Add(i);
                        i++;
                    }
                    if (!found)
                    {
                        foreach (int index in SortedByYear)
                        {
                            if (((MovieXML)results[index]).Title?.Contains(searchTerm) == true && ((MovieXML)results[index]).Year != null)
                            {
                                foundIndex = index;
                                found = true;
                                break;
                            }

                            if (((MovieXML)results[index]).Title?.Contains(searchTerm) == true)
                            {
                                foundIndex = index;
                                found = true;
                            }
                        }

                        if (!found && SortedByYear.Count > 0)
                        {
                            foundIndex = SortedByYear[0];
                            found = true;
                        }
                    }
                }
                else
                {
                    foreach (MovieXML movieXML in results)
                    {
                        if (movieXML.Title == searchTerm)
                        {
                            foundIndex = i;
                            found = true;
                            break;
                        }
                        else if (movieXML.Title?.Contains(searchTerm) == true)
                        {
                            foundIndex = i;
                            found = true;
                        }
                        i++;
                    }
                }
            }

            if (found)
            {
                object temp = results[0];
                results[0] = results[foundIndex];
                results[foundIndex] = temp;
            }
        }

        public static void SetBestMatchOnTopInTVShowResults(object[]? results, TVShow? tvShow, string? searchTerm)
        {
            if (results == null || results.Length == 0 || tvShow == null)
            {
                return;
            }

            searchTerm ??= string.Empty;

            int i = 0;
            bool found = false;
            int foundIndex = 0;

            if (tvShow.ID != null)
            {
                foreach (TVShowXML tvShowXML in results)
                {
                    if (tvShow.ID == tvShowXML.ID)
                    {
                        foundIndex = i;
                        found = true;
                        break;
                    }
                    i++;
                }
            }
            else
            {
                if (tvShow.Year != null)
                {
                    List<int> sortedByYear = [];
                    foreach (TVShowXML tvShowXML in results)
                    {
                        if (tvShowXML.Year != null)
                        {
                            if (tvShowXML.Year == tvShow.Year)
                            {
                                if (TVShowMatchRanker.TitleOrAliasEquals(tvShowXML, searchTerm))
                                {
                                    foundIndex = i;
                                    found = true;
                                    break;
                                }
                            }
                        }

                        if (TVShowMatchRanker.TitleOrAliasEquals(tvShowXML, searchTerm))
                        {
                            foundIndex = i;
                            found = true;
                        }

                        //Year not defined or no year and title match items
                        sortedByYear.Add(i);
                        i++;
                    }

                    if (!found)
                    {
                        foreach (int index in sortedByYear)
                        {
                            if (TVShowMatchRanker.TitleOrAliasContains((TVShowXML)results[index], searchTerm) && ((TVShowXML)results[index]).Year != null)
                            {
                                foundIndex = index;
                                found = true;
                                break;
                            }

                            if (TVShowMatchRanker.TitleOrAliasContains((TVShowXML)results[index], searchTerm))
                            {
                                foundIndex = index;
                                found = true;
                            }
                        }

                        if (!found && sortedByYear.Count > 0)
                        {
                            foundIndex = sortedByYear[0];
                            found = true;
                        }
                    }
                }
                else
                {
                    foreach (TVShowXML tvShowXML in results)
                    {
                        if (TVShowMatchRanker.TitleOrAliasEquals(tvShowXML, searchTerm))
                        {
                            foundIndex = i;
                            found = true;
                            break;
                        }
                        else if (TVShowMatchRanker.TitleOrAliasContains(tvShowXML, searchTerm))
                        {
                            foundIndex = i;
                            found = true;
                        }
                        i++;
                    }
                }
            }

            if (found)
            {
                object temp = results[0];
                results[0] = results[foundIndex];
                results[foundIndex] = temp;
            }
        }
    }
}
