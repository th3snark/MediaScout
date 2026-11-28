using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaScout.Models.XML;

namespace MediaScout.ViewModels.Dialogs
{
    /// <summary>Chooses which of a movie's or TV show's titles (its own, or one of its alternative titles) to use.</summary>
    public sealed partial class TitleSelectionViewModel : DialogViewModel
    {
        private readonly string? _originalTitle;

        public TitleSelectionViewModel(MovieXML movieXML) : this(movieXML.Title, movieXML.AlternativeTitles)
        {
        }

        public TitleSelectionViewModel(TVShowXML tvShowXML) : this(tvShowXML.Title, tvShowXML.AlternativeTitles)
        {
        }

        private TitleSelectionViewModel(string? title, IEnumerable<string> alternativeTitles)
        {
            List<string> titles = [title!];
            titles.AddRange(alternativeTitles);
            Titles = titles;

            _originalTitle = title;
            SelectedTitle = title;
        }

        public IReadOnlyList<string> Titles { get; }

        [ObservableProperty]
        public partial string? SelectedTitle { get; set; }

        [RelayCommand]
        private void Ok() => Close(true);

        // Cancelling hands back the item's own title, whatever was picked in the list.
        [RelayCommand]
        private void Cancel()
        {
            SelectedTitle = _originalTitle;
            Close(false);
        }
    }
}
