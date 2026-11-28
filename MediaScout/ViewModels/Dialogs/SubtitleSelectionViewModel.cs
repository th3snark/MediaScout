using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaScout.MetadataService.OpenSubtitles.Model;

namespace MediaScout.ViewModels.Dialogs
{
    /// <summary>
    /// Manual fallback for when AutoSelectSubtitle is off, or the automatic pass wants a second opinion - shows every search
    /// result across every requested language in one flat, sortable grid rather than pre-filtering, since a user comparing
    /// candidates by eye often wants to see the full field (e.g. to pick a specific release over the auto-ranked "best" one).
    /// </summary>
    public sealed partial class SubtitleSelectionViewModel : DialogViewModel
    {
        public SubtitleSelectionViewModel(string itemName, IEnumerable<Subtitle> results)
        {
            ItemName = itemName;
            Rows = results.Select(s => new SubtitleSearchResultRow(s)).ToList();
        }

        public string ItemName { get; }

        public IReadOnlyList<SubtitleSearchResultRow> Rows { get; }

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(SelectCommand))]
        public partial SubtitleSearchResultRow? SelectedRow { get; set; }

        /// <summary>The chosen subtitle; null unless the user selected one.</summary>
        public Subtitle? Selected { get; private set; }

        [RelayCommand(CanExecute = nameof(CanSelect))]
        private void Select()
        {
            Selected = SelectedRow!.Subtitle;
            Close(true);
        }

        private bool CanSelect() => SelectedRow != null;

        [RelayCommand]
        private void Cancel()
        {
            Selected = null;
            Close(false);
        }
    }

    /// <summary>
    /// Flattens a Subtitle for grid binding and sorting - Language/Variant/Uploader all come from nested Attributes/Uploader
    /// objects that a DataGridTextColumn cannot reach cleanly on its own without a value converter per field.
    /// </summary>
    public sealed class SubtitleSearchResultRow
    {
        public Subtitle Subtitle { get; }

        public string Language { get; }

        public string Variant { get; }

        public bool MatchesYourFile { get; }

        public bool Hd { get; }

        public bool FromTrusted { get; }

        public bool MachineOrAiTranslated { get; }

        public string? Release { get; }

        public string? Uploader { get; }

        public int DownloadCount { get; }

        public SubtitleSearchResultRow(Subtitle subtitle)
        {
            Subtitle = subtitle;
            SubtitleAttributes? attributes = subtitle.Attributes;

            Language = attributes?.Language ?? string.Empty;
            Variant = attributes?.HearingImpaired == true ? "SDH" : attributes?.ForeignPartsOnly == true ? "Forced" : "Full";
            MatchesYourFile = attributes?.MovieHashMatch ?? false;
            Hd = attributes?.Hd ?? false;
            FromTrusted = attributes?.FromTrusted ?? false;
            MachineOrAiTranslated = (attributes?.MachineTranslated ?? false) || (attributes?.AiTranslated ?? false);
            Release = attributes?.Release;
            Uploader = attributes?.Uploader?.Name;
            DownloadCount = attributes?.DownloadCount ?? 0;
        }
    }
}
