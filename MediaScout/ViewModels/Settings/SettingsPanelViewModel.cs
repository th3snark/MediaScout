using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;

namespace MediaScout.ViewModels.Settings
{
    /// <summary>
    /// Base for the Settings dialog's panels. A panel property is named after the setting it shows. Ticks, drop-downs and
    /// numbers save as soon as they change; text boxes hold what is typed (so previews can follow every keystroke) and save
    /// when <see cref="CommitPending"/> runs, which the view calls when focus leaves a box and the dialog calls on closing.
    /// </summary>
    public abstract class SettingsPanelViewModel : ObservableObject
    {
        private readonly Dictionary<string, string> _edits = [];

        protected SettingsPanelViewModel(ISettingsStore store, IMessenger messenger)
        {
            Store = store;
            Messenger = messenger;
        }

        protected ISettingsStore Store { get; }

        protected IMessenger Messenger { get; }

        /// <summary>True while a text box holds something that has not been saved yet.</summary>
        public bool HasPendingEdits => _edits.Count > 0;

        protected T Get<T>([CallerMemberName] string? name = null) => Store.Get<T>(name!);

        /// <summary>Saves a changed value straight away. Returns false, and does nothing, when it is the value already saved.</summary>
        protected bool Set<T>(T value, [CallerMemberName] string? name = null)
        {
            if (EqualityComparer<T>.Default.Equals(Store.Get<T>(name!), value))
            {
                return false;
            }

            Store.Set(name!, value);
            Store.Save();
            OnPropertyChanged(name);
            return true;
        }

        /// <summary>The text of a text-box setting: what has been typed, or else what is saved.</summary>
        protected string GetText([CallerMemberName] string? name = null) =>
            _edits.TryGetValue(name!, out string? edit) ? edit : ToDisplay(name!, Store.Get<string?>(name!) ?? string.Empty);

        /// <summary>Takes what was typed into a text box; it is saved later, by <see cref="CommitPending"/>.</summary>
        protected void SetText(string? value, [CallerMemberName] string? name = null)
        {
            value ??= string.Empty;
            if (GetText(name) == value)
            {
                return;
            }

            _edits[name!] = value;
            OnPropertyChanged(name);
            TextEdited(name!, value);
        }

        /// <summary>Saves every text box edit that has been made, dropping (and showing again the saved value of) any that is not valid.</summary>
        public void CommitPending()
        {
            foreach ((string name, string typed) in _edits.ToList())
            {
                _edits.Remove(name);
                if (!IsValidText(name, typed))
                {
                    OnPropertyChanged(name);
                    TextEdited(name, GetText(name));
                    continue;
                }

                string stored = ToStored(name, typed);
                if (Store.Get<string?>(name) != stored)
                {
                    Store.Set(name, stored);
                    Store.Save();
                    TextCommitted(name, stored);
                }
            }
        }

        /// <summary>Shows the saved values again, after a Reset or a preset is loaded, forgetting anything typed and not saved.</summary>
        public void Reload()
        {
            _edits.Clear();
            OnPropertyChanged(string.Empty);
            Reloaded();
        }

        /// <summary>How a saved text value reads in its box (some are stored in an encoded form).</summary>
        protected virtual string ToDisplay(string name, string stored) => stored;

        protected virtual string ToStored(string name, string display) => display;

        /// <summary>Whether what was typed may be saved; a value that is not reverts to the saved one.</summary>
        protected virtual bool IsValidText(string name, string typed) => true;

        /// <summary>Called as a text box changes, so previews and counts can follow what is being typed.</summary>
        protected virtual void TextEdited(string name, string text)
        {
        }

        /// <summary>Called after a changed text value has been saved.</summary>
        protected virtual void TextCommitted(string name, string stored)
        {
        }

        /// <summary>Called after <see cref="Reload"/>, for anything a panel derives from its settings.</summary>
        protected virtual void Reloaded()
        {
        }
    }
}
