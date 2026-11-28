using System.Collections.Generic;
using System.Collections.Specialized;

namespace MediaScout.ViewModels.Settings
{
    /// <summary>The user's saved settings, by name, so the Settings dialog's view models can be exercised without touching the real ones.</summary>
    public interface ISettingsStore
    {
        T Get<T>(string name);

        void Set<T>(string name, T value);

        /// <summary>A list-valued setting (the movie and TV folders); empty when it has never been set.</summary>
        IReadOnlyList<string> GetList(string name);

        void SetList(string name, IEnumerable<string> values);

        void Save();

        /// <summary>Puts every setting back to its default.</summary>
        void Reset();
    }

    /// <summary>The real thing: the application's user settings (<c>user.config</c>).</summary>
    public sealed class UserSettingsStore : ISettingsStore
    {
        private static Properties.Settings Settings => Properties.Settings.Default;

        public T Get<T>(string name) => (T)Settings[name];

        public void Set<T>(string name, T value) => Settings[name] = value;

        public IReadOnlyList<string> GetList(string name)
        {
            List<string> values = [];
            if (Settings[name] is StringCollection collection)
            {
                foreach (string? value in collection)
                {
                    if (value != null)
                    {
                        values.Add(value);
                    }
                }
            }

            return values;
        }

        public void SetList(string name, IEnumerable<string> values)
        {
            StringCollection collection = [];
            foreach (string value in values)
            {
                collection.Add(value);
            }

            Settings[name] = collection;
        }

        public void Save() => Settings.Save();

        public void Reset() => Settings.Reset();
    }
}
