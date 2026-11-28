using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using MediaScout.Helpers;
using MediaScout.ViewModels.Settings;

namespace MediaScout.Services
{
    /// <summary>The Settings dialog's questions and pickers as real windows, owned by the dialog.</summary>
    public sealed class SettingsInteraction : ISettingsInteraction
    {
        private readonly Window _owner;

        public SettingsInteraction(Window owner) => _owner = owner;

        public bool Confirm(string question, string caption, MessageBoxImage icon = MessageBoxImage.Question) =>
            AppMessageBox.Show(_owner, question, caption, MessageBoxButton.YesNo, icon, MessageBoxResult.No) == MessageBoxResult.Yes;

        public (bool Yes, bool DontAskAgain) ConfirmWithDontAskAgain(string question, string caption, MessageBoxImage icon = MessageBoxImage.Question)
        {
            MessageBoxResult answer = AppMessageBox.Show(_owner, question, caption, MessageBoxButton.YesNo, icon, MessageBoxResult.No, "Don't ask again", out bool ticked);
            return (answer == MessageBoxResult.Yes, ticked);
        }

        public void Inform(string message, string caption, MessageBoxImage icon = MessageBoxImage.Information) =>
            AppMessageBox.Show(_owner, message, caption, MessageBoxButton.OK, icon);

        public UnsavedChangesChoice AskUnsavedChanges(string presetName, IReadOnlyList<string> changedSettings, string action)
        {
            string shown = string.Join(", ", changedSettings.Take(6)) + (changedSettings.Count > 6 ? $" and {changedSettings.Count - 6} more" : string.Empty);
            MessageBoxResult answer = AppMessageBox.Show(_owner,
                $"Your settings have changed since the preset \"{presetName}\" was saved ({shown}).\n\n" +
                $"Save them to \"{presetName}\" before you {action}?\n\n" +
                "Yes - save, then continue\nNo - continue without saving\nCancel - stay as you are",
                MessageCaptions.Presets, MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.Cancel);
            return answer switch
            {
                MessageBoxResult.Yes => UnsavedChangesChoice.Save,
                MessageBoxResult.No => UnsavedChangesChoice.Discard,
                _ => UnsavedChangesChoice.Cancel,
            };
        }

        public string? BrowseForFolder(string description, string? startFolder)
        {
            System.Windows.Forms.FolderBrowserDialog browser = new() { Description = description };
            if (!string.IsNullOrEmpty(startFolder) && Directory.Exists(startFolder))
            {
                browser.SelectedPath = startFolder;
            }

            return browser.ShowDialog() == System.Windows.Forms.DialogResult.OK ? browser.SelectedPath : null;
        }

        public IReadOnlyList<string>? EditFolders(bool movies)
        {
            FoldersDialog dialog = new(movies) { Owner = _owner };
            return dialog.ShowDialog() == true ? dialog.Folders : null;
        }

        public (string Name, string Description)? PromptForPresetName(IReadOnlyList<string> existingFileNames, string initialName = "", string initialDescription = "", string note = "")
        {
            SavePresetAsDialog dialog = new(existingFileNames, initialName, initialDescription, note) { Owner = _owner };
            return dialog.ShowDialog() == true ? (dialog.PresetName!, dialog.PresetDescription!) : null;
        }

        public Models.Preset? ChoosePreset(IReadOnlyList<Models.Preset> presets, Models.Preset? current)
        {
            OpenPresetDialog dialog = new(presets, current) { Owner = _owner };
            return dialog.ShowDialog() == true ? dialog.ChosenPreset : null;
        }

        public void OpenFolder(string path) => ExplorerHelper.OpenFolder(path);

        public void OpenUrl(string url) => WebLinkHelper.OpenUrl(url);

        public void RestartApplication() => AppRestartHelper.RestartNow();
    }
}
