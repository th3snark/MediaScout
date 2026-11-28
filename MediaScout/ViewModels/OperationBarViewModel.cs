using System.Windows.Shell;
using CommunityToolkit.Mvvm.ComponentModel;

namespace MediaScout.ViewModels
{
    /// <summary>
    /// What the window shows while an operation runs: whether the Pause / Cancel / Cancel All bar is up, whether the run is
    /// paused, and the taskbar progress. <see cref="Services.OperationsEngine"/> writes it; the main window only reflects it,
    /// so the engine needs no reference to the window or its controls.
    /// </summary>
    public sealed partial class OperationBarViewModel : ObservableObject
    {
        [ObservableProperty]
        public partial bool IsVisible { get; set; }

        [ObservableProperty]
        public partial bool IsPaused { get; set; }

        [ObservableProperty]
        public partial TaskbarItemProgressState ProgressState { get; set; } = TaskbarItemProgressState.None;

        [ObservableProperty]
        public partial double ProgressValue { get; set; }
    }
}
