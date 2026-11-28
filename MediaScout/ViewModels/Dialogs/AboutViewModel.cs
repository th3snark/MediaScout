using System;
using CommunityToolkit.Mvvm.Input;

namespace MediaScout.ViewModels.Dialogs
{
    /// <summary>
    /// The About box, and the splash screen shown at start-up (which is the same window without the OK button and the links).
    /// </summary>
    public sealed partial class AboutViewModel : DialogViewModel
    {
        public AboutViewModel(bool isSplash, Version version)
        {
            IsSplash = isSplash;
            VersionText = FormatVersion(version);
        }

        public bool IsSplash { get; }

        public string VersionText { get; }

        public bool ShowButtonsAndLinks => !IsSplash;

        public static string FormatVersion(Version version) =>
            String.Format("Version: {0}.{1}.{2}.{3}", version.Major, version.Minor, version.Build, version.Revision);

        /// <summary>
        /// The splash-screen instance is shown non-modally (Show(), not ShowDialog() - see MediaScoutApp.OnStartup), where setting
        /// DialogResult throws, so it closes instead of reporting a result. The OK button is hidden in that mode, but IsDefault and
        /// IsCancel still route Enter and Esc to it regardless of visibility, so this guard is load-bearing.
        /// </summary>
        public bool ClosesWithoutAResult => IsSplash;

        [RelayCommand]
        private void Ok() => Close(ClosesWithoutAResult ? null : true);
    }
}
