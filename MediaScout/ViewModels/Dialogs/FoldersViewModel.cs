using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace MediaScout.ViewModels.Dialogs
{
    /// <summary>Edits the list of root folders that are scanned and used as rename/move destinations (one dialog for Movies, one for TV).</summary>
    public sealed partial class FoldersViewModel : DialogViewModel
    {
        private readonly Func<string, string?> _pickFolder;
        private readonly Func<string, bool> _confirmRemove;

        /// <param name="initialFolders">The folders the list starts with.</param>
        /// <param name="pickFolder">Lets the user browse for a folder (given the prompt); null when they cancel.</param>
        /// <param name="confirmRemove">Asks whether to remove the named folder from the list.</param>
        public FoldersViewModel(bool isMovieFolders, IEnumerable<string>? initialFolders, Func<string, string?> pickFolder, Func<string, bool> confirmRemove)
        {
            IsMovieFolders = isMovieFolders;
            _pickFolder = pickFolder;
            _confirmRemove = confirmRemove;

            Folders = initialFolders == null ? [] : [.. initialFolders];
        }

        public bool IsMovieFolders { get; }

        public ObservableCollection<string> Folders { get; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasSelection))]
        [NotifyCanExecuteChangedFor(nameof(DeleteCommand))]
        public partial string? SelectedFolder { get; set; }

        public bool HasSelection => SelectedFolder != null;

        [RelayCommand]
        private void Add()
        {
            string? folder = _pickFolder(IsMovieFolders ? "Select Movie folder" : "Select TV folder");
            if (folder != null)
            {
                Folders.Add(folder);
            }
        }

        [RelayCommand(CanExecute = nameof(HasSelection))]
        private void Delete()
        {
            string? selected = SelectedFolder;
            if (selected != null && _confirmRemove(selected))
            {
                Folders.Remove(selected);
            }
        }

        [RelayCommand]
        private void Ok() => Close(true);

        [RelayCommand]
        private void Cancel() => Close(false);
    }
}
