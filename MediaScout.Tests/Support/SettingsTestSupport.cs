using System.Collections.Generic;
using System.Threading.Tasks;
using System.Linq;
using System.Windows;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Enums;
using MediaScout.Models;
using MediaScout.ViewModels.Settings;

namespace MediaScout.Tests.Support;

/// <summary>Settings held in memory, with a count of how often they were saved, so a view model can be checked without the real user.config.</summary>
internal sealed class InMemorySettingsStore : ISettingsStore
{
    private readonly Dictionary<string, object?> _defaults = [];
    private readonly Dictionary<string, object?> _values = [];
    private readonly Dictionary<string, List<string>> _lists = [];

    public int SaveCount { get; private set; }

    public int ResetCount { get; private set; }

    /// <summary>The value held for a setting, or null if it has never been set.</summary>
    public object? this[string name] => _values.TryGetValue(name, out object? value) ? value : null;

    public InMemorySettingsStore With(string name, object? value)
    {
        _values[name] = value;
        _defaults[name] = value;
        return this;
    }

    public T Get<T>(string name) => _values.TryGetValue(name, out object? value) && value is T typed ? typed : default!;

    public void Set<T>(string name, T value) => _values[name] = value;

    public IReadOnlyList<string> GetList(string name) => _lists.TryGetValue(name, out List<string>? list) ? list : [];

    public void SetList(string name, IEnumerable<string> values) => _lists[name] = [.. values];

    public void Save() => SaveCount++;

    public void Reset()
    {
        ResetCount++;
        _values.Clear();
        foreach ((string name, object? value) in _defaults)
        {
            _values[name] = value;
        }

        _lists.Clear();
    }
}

/// <summary>Stands in for the main window: records what the Settings dialog asked it to do.</summary>
internal sealed class FakeSettingsHost : ISettingsHost
{
    public string CacheDirectory { get; set; } = string.Empty;

    public List<double> FontSizes { get; } = [];

    public List<TranscriptDockMode> DockModes { get; } = [];

    public int StateInitialised { get; private set; }

    public int CacheEmptied { get; private set; }

    public int CacheOpened { get; private set; }

    /// <summary>What emptying the cache does to the files, for a test that checks the counts afterwards.</summary>
    public System.Action? WhenCacheEmptied { get; set; }

    public void ApplyAppFontSizeFromSettings(double fontSize) => FontSizes.Add(fontSize);

    public void ApplyTranscriptDockModeFromSettings(TranscriptDockMode mode) => DockModes.Add(mode);

    public void InitializeBusinessStateFromSettings() => StateInitialised++;

    public int DisplaySettingsApplied { get; private set; }

    public void ApplyDisplaySettingsFromSettings() => DisplaySettingsApplied++;

    public void EmptyCache()
    {
        CacheEmptied++;
        WhenCacheEmptied?.Invoke();
    }

    public void OpenCacheFolder() => CacheOpened++;
}

/// <summary>Stands in for the user: answers questions and pickers from a script and records what was shown.</summary>
internal sealed class FakeSettingsInteraction : ISettingsInteraction
{
    public bool ConfirmAnswer { get; set; } = true;

    public List<string> Questions { get; } = [];

    public Queue<string?> FolderPicks { get; } = [];

    public List<(string Description, string? Start)> FolderBrowsed { get; } = [];

    public IReadOnlyList<string>? EditedFolders { get; set; }

    public List<bool> FolderEditorsOpened { get; } = [];

    public (string Name, string Description)? PresetNameAnswer { get; set; }

    public List<IReadOnlyList<string>> PresetNamePromptedWith { get; } = [];

    public List<string> FoldersOpened { get; } = [];

    public List<string> UrlsOpened { get; } = [];

    public int Restarts { get; private set; }

    public bool Confirm(string question, string caption, MessageBoxImage icon = MessageBoxImage.Question)
    {
        Questions.Add(question);
        return ConfirmAnswer;
    }

    /// <summary>Whether <see cref="ConfirmWithDontAskAgain"/> answers with its tick box ticked.</summary>
    public bool DontAskAgainAnswer { get; set; }

    public (bool Yes, bool DontAskAgain) ConfirmWithDontAskAgain(string question, string caption, MessageBoxImage icon = MessageBoxImage.Question)
    {
        Questions.Add(question);
        return (ConfirmAnswer, DontAskAgainAnswer);
    }

    public string? BrowseForFolder(string description, string? startFolder)
    {
        FolderBrowsed.Add((description, startFolder));
        return FolderPicks.Count > 0 ? FolderPicks.Dequeue() : null;
    }

    public IReadOnlyList<string>? EditFolders(bool movies)
    {
        FolderEditorsOpened.Add(movies);
        return EditedFolders;
    }

    public List<(string Name, string Description)> PresetNameStartedWith { get; } = [];

    public Preset? PresetChoiceAnswer { get; set; }

    public List<(IReadOnlyList<Preset> Presets, Preset? Current)> PresetChoicesShown { get; } = [];

    public List<string> PresetNameNotes { get; } = [];

    public (string Name, string Description)? PromptForPresetName(IReadOnlyList<string> existingFileNames, string initialName = "", string initialDescription = "", string note = "")
    {
        PresetNamePromptedWith.Add(existingFileNames);
        PresetNameStartedWith.Add((initialName, initialDescription));
        PresetNameNotes.Add(note);
        return PresetNameAnswer;
    }

    public List<string> Informed { get; } = [];

    public void Inform(string message, string caption, MessageBoxImage icon = MessageBoxImage.Information) => Informed.Add(message);

    public UnsavedChangesChoice UnsavedChangesAnswer { get; set; } = UnsavedChangesChoice.Discard;

    public List<(string Preset, IReadOnlyList<string> Changed, string Action)> UnsavedChangesAsked { get; } = [];

    public UnsavedChangesChoice AskUnsavedChanges(string presetName, IReadOnlyList<string> changedSettings, string action)
    {
        UnsavedChangesAsked.Add((presetName, changedSettings, action));
        return UnsavedChangesAnswer;
    }

    public Preset? ChoosePreset(IReadOnlyList<Preset> presets, Preset? current)
    {
        PresetChoicesShown.Add((presets, current));
        return PresetChoiceAnswer;
    }

    public void OpenFolder(string path) => FoldersOpened.Add(path);

    public void OpenUrl(string url) => UrlsOpened.Add(url);

    public void RestartApplication() => Restarts++;
}

/// <summary>Answers the credential tests from a script; a test can hold one open (see <see cref="Gate"/>) to look at the "Testing..." state.</summary>
internal sealed class FakeCredentialTester : IServiceCredentialTester
{
    public (bool Success, string Message) Answer { get; set; } = (true, "OK");

    /// <summary>When set, each test waits for it to be completed before answering.</summary>
    public TaskCompletionSource? Gate { get; set; }

    public List<string> Calls { get; } = [];

    public Task<(bool Success, string Message)> TestTMDBAsync(string authToken) => Run($"TMDB:{authToken}");

    public Task<(bool Success, string Message)> TestTVDBAsync(string apiKey, string pin) => Run($"TVDB:{apiKey}/{pin}");

    public Task<(bool Success, string Message)> TestOpenSubtitlesAsync(string username, string password) => Run($"OpenSubtitles:{username}/{password}");

    private async Task<(bool Success, string Message)> Run(string call)
    {
        Calls.Add(call);
        if (Gate != null)
        {
            await Gate.Task;
        }

        return Answer;
    }
}

/// <summary>Presets held in a list instead of the presets folder, recording what the panel did with them.</summary>
internal sealed class FakePresetService : IPresetService
{
    public List<Preset> Presets { get; } = [];

    public IReadOnlyList<string> BuiltInPresetNames { get; set; } = ["Default", "Organize"];

    public Dictionary<string, object> Captured { get; set; } = new() { ["SilentMode"] = true };

    public List<Dictionary<string, object>> Applied { get; } = [];

    public List<Preset> Saved { get; } = [];

    public List<string> Deleted { get; } = [];

    public int Restored { get; private set; }

    public string Folder { get; set; } = "PresetsFolder";

    public IReadOnlyList<Preset> List() => [.. Presets];

    public Dictionary<string, object> CaptureCurrentSettings() => Captured;

    public void ApplyToLiveSettings(Dictionary<string, object> values) => Applied.Add(values);

    public void Save(Preset preset)
    {
        Saved.Add(preset);
        preset.FileName = preset.Name + ".json";
        Presets.RemoveAll(p => p.FileName == preset.FileName);
        Presets.Add(preset);
    }

    public void Delete(string fileName)
    {
        Deleted.Add(fileName);
        Presets.RemoveAll(p => p.FileName == fileName);
    }

    public void RestoreBuiltInPresets() => Restored++;

    public string EnsurePresetsFolder() => Folder;
}

/// <summary>Collects the messages of one type sent through a messenger.</summary>
internal sealed class MessageLog<T> where T : class
{
    private MessageLog()
    {
    }

    public List<T> Messages { get; } = [];

    public static MessageLog<T> Watch(IMessenger messenger)
    {
        MessageLog<T> log = new();
        messenger.Register<MessageLog<T>, T>(log, (recipient, message) => recipient.Messages.Add(message));
        return log;
    }

    public int Count => Messages.Count;

    public T Single() => Messages.Single();
}

/// <summary>Records which properties a view model said had changed.</summary>
internal sealed class ChangeLog
{
    public ChangeLog(System.ComponentModel.INotifyPropertyChanged source) => source.PropertyChanged += (_, e) => Names.Add(e.PropertyName ?? string.Empty);

    public List<string> Names { get; } = [];

    public bool Saw(string name) => Names.Contains(name);
}

/// <summary>The application's own default settings, as an in-memory store, so panels show what a new user sees.</summary>
internal static class SettingsDefaults
{
    public static InMemorySettingsStore CreateStore()
    {
        InMemorySettingsStore store = new();
        // The settings class is internal to the app, so it is reached by reflection.
        System.Type settingsType = typeof(ISettingsStore).Assembly.GetType("MediaScout.Properties.Settings")!;
        System.Configuration.SettingsBase defaults = (System.Configuration.SettingsBase)settingsType.GetProperty("Default")!.GetValue(null)!;
        foreach (System.Configuration.SettingsProperty property in defaults.Properties)
        {
            string? text = property.DefaultValue as string;
            if (text == null || property.PropertyType == typeof(System.Collections.Specialized.StringCollection))
            {
                continue;
            }

            object? value = property.PropertyType == typeof(string) ? text : System.ComponentModel.TypeDescriptor.GetConverter(property.PropertyType).ConvertFromInvariantString(text);
            store.With(property.Name, value);
        }

        return store;
    }
}
