using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace MediaScout.ViewModels.Dialogs
{
    /// <summary>
    /// The state and commands behind a modal dialog. The window shows it as its DataContext and closes itself when
    /// <see cref="CloseRequested"/> fires (true accepts, false or null dismisses), so the dialog's code-behind has nothing left
    /// to decide.
    /// </summary>
    public abstract class DialogViewModel : ObservableObject
    {
        public event Action<bool?>? CloseRequested;

        protected void Close(bool? result) => CloseRequested?.Invoke(result);
    }
}
