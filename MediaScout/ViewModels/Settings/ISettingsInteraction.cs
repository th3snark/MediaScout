using System.Collections.Generic;
using System.Windows;

namespace MediaScout.ViewModels.Settings
{
    /// <summary>What the user chose when asked about settings changed since the active preset was saved.</summary>
    public enum UnsavedChangesChoice
    {
        Cancel,
        Save,
        Discard,
    }

    /// <summary>The questions and pickers the Settings dialog puts in front of the user, so its view models can be exercised without any window.</summary>
    public interface ISettingsInteraction
    {
        /// <summary>A Yes/No question with No as the default; true when answered Yes.</summary>
        bool Confirm(string question, string caption, MessageBoxImage icon = MessageBoxImage.Question);

        /// <summary>
        /// A Yes/No question with No as the default and a "Don't ask again" tick box: whether it was answered Yes, and whether the
        /// box was ticked (which only counts with Yes).
        /// </summary>
        (bool Yes, bool DontAskAgain) ConfirmWithDontAskAgain(string question, string caption, MessageBoxImage icon = MessageBoxImage.Question);

        /// <summary>Tells the user something; there is nothing to answer.</summary>
        void Inform(string message, string caption, MessageBoxImage icon = MessageBoxImage.Information);

        /// <summary>
        /// Asks what to do with settings changed since a preset was last saved or opened, before <paramref name="action"/>
        /// (such as "open another preset") goes ahead. <paramref name="changedSettings"/> names what differs.
        /// </summary>
        UnsavedChangesChoice AskUnsavedChanges(string presetName, IReadOnlyList<string> changedSettings, string action);

        /// <summary>Lets the user pick a folder; null when cancelled.</summary>
        string? BrowseForFolder(string description, string? startFolder);

        /// <summary>Lets the user edit the movie or TV folder list; null when cancelled.</summary>
        IReadOnlyList<string>? EditFolders(bool movies);

        /// <summary>
        /// Asks for the name and description to save the current settings as a preset; null when cancelled. The boxes start with
        /// the name and description given (those of the preset being saved from, or a suggestion); <paramref name="note"/>, when
        /// there is one, says why a new preset is being made.
        /// </summary>
        (string Name, string Description)? PromptForPresetName(IReadOnlyList<string> existingFileNames, string initialName = "", string initialDescription = "", string note = "");

        /// <summary>Lets the user pick which preset to open, the current one chosen to start with; null when cancelled.</summary>
        Models.Preset? ChoosePreset(IReadOnlyList<Models.Preset> presets, Models.Preset? current);

        void OpenFolder(string path);

        void OpenUrl(string url);

        void RestartApplication();
    }
}
