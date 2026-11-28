using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Helpers;
using MediaScout.Messages;

namespace MediaScout.ViewModels.Settings
{
    /// <summary>The General panel: language, file types, file-name clean-up, start-up, display, behaviour and updates.</summary>
    public sealed partial class GeneralSettingsViewModel : SettingsPanelViewModel
    {
        private readonly ISettingsHost _host;
        private readonly ISettingsInteraction _interaction;

        public GeneralSettingsViewModel(ISettingsStore store, IMessenger messenger, ISettingsHost host, ISettingsInteraction interaction)
            : base(store, messenger)
        {
            _host = host;
            _interaction = interaction;
        }

        /// <summary>Raised with the new value when Silent Mode is switched, for the panels whose prompts it also turns off.</summary>
        public event EventHandler<bool>? SilentModeChanged;

        /// <summary>Raised once the user has confirmed resetting every setting.</summary>
        public event EventHandler? ResetRequested;

        /// <summary>The index of the chosen language in the list the panel shows.</summary>
        public int Language
        {
            get => Get<int>();
            set => Set(value);
        }

        public string AllowedFileTypes
        {
            get => GetText();
            set => SetText(value);
        }

        public string FileNameReplaceChar
        {
            get => GetText();
            set => SetText(value);
        }

        /// <summary>The name of the replacement character in brackets, e.g. "(Space)", for the label beside its box.</summary>
        public string FileNameReplaceCharName => DisplayNameOf(FileNameReplaceChar);

        /// <summary>The tab shown at start-up: "Movies" or "TVSeries".</summary>
        public string StartTab
        {
            get => Get<string>();
            set
            {
                if (!string.IsNullOrEmpty(value))
                {
                    Set(value);
                }
            }
        }

        public bool StartMaximised
        {
            get => Get<bool>();
            set => Set(value);
        }

        public double AppFontSize
        {
            get => Get<double>();
            set
            {
                if (value > 0 && Set(value))
                {
                    _host.ApplyAppFontSizeFromSettings(value); // takes effect in the running session straight away
                }
            }
        }

        /// <summary>Shows small badges on the movie and TV show rows for what has been done to each this session.</summary>
        public bool ShowSessionBadges
        {
            get => Get<bool>();
            set
            {
                if (Set(value))
                {
                    OnPropertyChanged(nameof(CanKeepSessionBadges));
                    Messenger.Send(new SessionBadgeSettingsChangedMessage());
                }
            }
        }

        /// <summary>Keeps the badges for the next session instead of clearing them when MediaScout closes.</summary>
        public bool KeepSessionBadges
        {
            get => Get<bool>();
            set
            {
                if (Set(value))
                {
                    Messenger.Send(new SessionBadgeSettingsChangedMessage());
                }
            }
        }

        /// <summary>Remembering badges only means something while they are shown.</summary>
        public bool CanKeepSessionBadges => ShowSessionBadges;

        public bool OverWriteFiles
        {
            get => Get<bool>();
            set => Set(value);
        }

        /// <summary>Turning it on or off also sets Overwrite Files to match, and tells the Metadata panel to follow.</summary>
        public bool SilentMode
        {
            get => Get<bool>();
            set
            {
                if (Set(value))
                {
                    OverWriteFiles = value;
                    SilentModeChanged?.Invoke(this, value);
                }
            }
        }

        public bool CheckForUpdatesOnStartup
        {
            get => Get<bool>();
            set => Set(value);
        }

        /// <summary>Adds the common video types the list lacks (see <see cref="Helpers.AllowedFileTypes.Common"/>), keeping the user's own, and saves at once.</summary>
        [RelayCommand]
        private void AddCommonFileTypes()
        {
            AllowedFileTypes = Helpers.AllowedFileTypes.WithCommon(AllowedFileTypes);
            CommitPending();
        }

        [RelayCommand]
        private void Reset()
        {
            if (_interaction.Confirm("Are You sure you want to reset all settings?", MessageCaptions.ResetSettings))
            {
                ResetRequested?.Invoke(this, EventArgs.Empty);
            }
        }

        protected override string ToDisplay(string name, string stored) =>
            name == nameof(FileNameReplaceChar) ? FileSystemHelper.DecodeFilenameReplaceChar(stored) : stored;

        protected override string ToStored(string name, string display) =>
            name == nameof(FileNameReplaceChar) ? FileSystemHelper.EncodeFilenameReplaceChar(display) : display;

        protected override void TextEdited(string name, string text)
        {
            if (name == nameof(FileNameReplaceChar))
            {
                OnPropertyChanged(nameof(FileNameReplaceCharName));
            }
        }

        protected override void TextCommitted(string name, string stored)
        {
            if (name == nameof(AllowedFileTypes))
            {
                Messenger.Send(new AllowedFileTypesChangedMessage(stored));
            }
        }

        private static readonly string[] DigitNames = ["Zero", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine"];

        // Unicode Standard character names for whitespace and control characters that are invisible in a text box, and for every
        // printable ASCII symbol (letters and digits are named programmatically below).
        private static readonly Dictionary<char, string> SymbolNames = new()
        {
            [' '] = "Space",
            ['\t'] = "Tab",
            ['\u00A0'] = "No-Break Space",
            ['!'] = "Exclamation Mark",
            ['"'] = "Quotation Mark",
            ['#'] = "Number Sign",
            ['$'] = "Dollar Sign",
            ['%'] = "Percent Sign",
            ['&'] = "Ampersand",
            ['\''] = "Apostrophe",
            ['('] = "Left Parenthesis",
            [')'] = "Right Parenthesis",
            ['*'] = "Asterisk",
            ['+'] = "Plus Sign",
            [','] = "Comma",
            ['-'] = "Hyphen-Minus",
            ['.'] = "Full Stop",
            ['/'] = "Solidus",
            [':'] = "Colon",
            [';'] = "Semicolon",
            ['<'] = "Less-Than Sign",
            ['='] = "Equals Sign",
            ['>'] = "Greater-Than Sign",
            ['?'] = "Question Mark",
            ['@'] = "Commercial At",
            ['['] = "Left Square Bracket",
            ['\\'] = "Reverse Solidus",
            [']'] = "Right Square Bracket",
            ['^'] = "Circumflex Accent",
            ['_'] = "Low Line",
            ['`'] = "Grave Accent",
            ['{'] = "Left Curly Bracket",
            ['|'] = "Vertical Line",
            ['}'] = "Right Curly Bracket",
            ['~'] = "Tilde",
        };

        /// <summary>The bracketed name of the first character of <paramref name="text"/>, or nothing for an empty box or a character with no standard name here.</summary>
        public static string DisplayNameOf(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            char c = text[0];
            if (SymbolNames.TryGetValue(c, out string? name))
            {
                return $"({name})";
            }

            if (c is >= 'A' and <= 'Z')
            {
                return $"(Latin Capital Letter {c})";
            }

            if (c is >= 'a' and <= 'z')
            {
                return $"(Latin Small Letter {char.ToUpperInvariant(c)})";
            }

            if (c is >= '0' and <= '9')
            {
                return $"(Digit {DigitNames[c - '0']})";
            }

            return string.Empty;
        }
    }
}
