using System;
using System.Linq;
using System.Windows;

namespace MediaScout.Helpers
{
    /// <summary>What a message box was asked to show; handed to <see cref="AppMessageBox.Handler"/>.</summary>
    /// <param name="CheckBoxText">The label of the tick box under the message (such as "Don't ask again"), or null when there is none.</param>
    public sealed record MessageBoxRequest(string Text, string Caption, MessageBoxButton Button, MessageBoxImage Icon, MessageBoxResult DefaultResult, MessageBoxOptions Options, string? CheckBoxText = null)
    {
        /// <summary>Whether the tick box ends up ticked; a <see cref="AppMessageBox.Handler"/> sets it to answer the box.</summary>
        public bool CheckBoxChecked { get; set; }
    }

    /// <summary>
    /// The app's message box: a drop-in for <see cref="MessageBox.Show(string)"/> with the same overloads, enums and results,
    /// drawn with the app's own theme (see <see cref="AppMessageBoxWindow"/>). Every message box in the app goes through here
    /// (<c>DialogNamingTests</c> enforces it). Safe to call from any thread: it marshals to the UI thread.
    /// </summary>
    public static class AppMessageBox
    {
        /// <summary>
        /// A hook that answers instead of showing a window, so an in-process test can drive code that raises a message box without
        /// blocking on it. <c>null</c> (the default) shows the real box. Not for production use.
        /// </summary>
        public static Func<MessageBoxRequest, MessageBoxResult>? Handler { get; set; }

        public static MessageBoxResult Show(string messageBoxText) =>
            Show(null, messageBoxText, string.Empty, MessageBoxButton.OK, MessageBoxImage.None, MessageBoxResult.None, MessageBoxOptions.None);

        public static MessageBoxResult Show(string messageBoxText, string caption) =>
            Show(null, messageBoxText, caption, MessageBoxButton.OK, MessageBoxImage.None, MessageBoxResult.None, MessageBoxOptions.None);

        public static MessageBoxResult Show(string messageBoxText, string caption, MessageBoxButton button) =>
            Show(null, messageBoxText, caption, button, MessageBoxImage.None, MessageBoxResult.None, MessageBoxOptions.None);

        public static MessageBoxResult Show(string messageBoxText, string caption, MessageBoxButton button, MessageBoxImage icon) =>
            Show(null, messageBoxText, caption, button, icon, MessageBoxResult.None, MessageBoxOptions.None);

        public static MessageBoxResult Show(string messageBoxText, string caption, MessageBoxButton button, MessageBoxImage icon, MessageBoxResult defaultResult) =>
            Show(null, messageBoxText, caption, button, icon, defaultResult, MessageBoxOptions.None);

        public static MessageBoxResult Show(string messageBoxText, string caption, MessageBoxButton button, MessageBoxImage icon, MessageBoxResult defaultResult, MessageBoxOptions options) =>
            Show(null, messageBoxText, caption, button, icon, defaultResult, options);

        public static MessageBoxResult Show(Window? owner, string messageBoxText) =>
            Show(owner, messageBoxText, string.Empty, MessageBoxButton.OK, MessageBoxImage.None, MessageBoxResult.None, MessageBoxOptions.None);

        public static MessageBoxResult Show(Window? owner, string messageBoxText, string caption) =>
            Show(owner, messageBoxText, caption, MessageBoxButton.OK, MessageBoxImage.None, MessageBoxResult.None, MessageBoxOptions.None);

        public static MessageBoxResult Show(Window? owner, string messageBoxText, string caption, MessageBoxButton button) =>
            Show(owner, messageBoxText, caption, button, MessageBoxImage.None, MessageBoxResult.None, MessageBoxOptions.None);

        public static MessageBoxResult Show(Window? owner, string messageBoxText, string caption, MessageBoxButton button, MessageBoxImage icon) =>
            Show(owner, messageBoxText, caption, button, icon, MessageBoxResult.None, MessageBoxOptions.None);

        public static MessageBoxResult Show(Window? owner, string messageBoxText, string caption, MessageBoxButton button, MessageBoxImage icon, MessageBoxResult defaultResult) =>
            Show(owner, messageBoxText, caption, button, icon, defaultResult, MessageBoxOptions.None);

        public static MessageBoxResult Show(Window? owner, string messageBoxText, string caption, MessageBoxButton button, MessageBoxImage icon, MessageBoxResult defaultResult, MessageBoxOptions options) =>
            Show(new MessageBoxRequest(messageBoxText, caption, button, icon, defaultResult, options), owner);

        /// <summary>
        /// A message box with a tick box under the message labelled <paramref name="checkBoxText"/> (such as "Don't ask again"),
        /// unticked to start with; <paramref name="isChecked"/> says whether it was ticked when the box closed.
        /// </summary>
        public static MessageBoxResult Show(Window? owner, string messageBoxText, string caption, MessageBoxButton button, MessageBoxImage icon, MessageBoxResult defaultResult, string checkBoxText, out bool isChecked)
        {
            MessageBoxRequest request = new(messageBoxText, caption, button, icon, defaultResult, MessageBoxOptions.None, checkBoxText);
            MessageBoxResult result = Show(request, owner);
            isChecked = request.CheckBoxChecked;
            return result;
        }

        private static MessageBoxResult Show(MessageBoxRequest request, Window? owner)
        {
            Func<MessageBoxRequest, MessageBoxResult>? handler = Handler;
            if (handler != null)
            {
                return handler(request);
            }

            Application? app = Application.Current;
            if (app == null)
            {
                // Before the Application exists (very early start-up) there is no theme to draw with: use the system box, which has
                // no tick box (so it stays unticked).
                return MessageBox.Show(request.Text, request.Caption, request.Button, request.Icon, request.DefaultResult, request.Options);
            }

            if (!app.Dispatcher.CheckAccess())
            {
                return app.Dispatcher.Invoke(() => Show(request, owner));
            }

            AppMessageBoxWindow window = new(request.Text, request.Caption, request.Button, request.Icon, request.DefaultResult, request.Options, request.CheckBoxText);
            Window? resolved = ResolveOwner(app, owner);
            if (resolved != null)
            {
                window.Owner = resolved;
            }
            else
            {
                window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                window.ShowInTaskbar = true; // nothing to hang off, so it must be reachable
            }

            AppMessageBoxWindow.PlaySound(request.Icon);
            _ = window.ShowDialog();
            request.CheckBoxChecked = window.IsCheckBoxChecked;
            return window.Result;
        }

        // The given owner if it is on screen, else whatever window the user is in, else the main window. An owner that has not been
        // shown cannot own a dialog (WPF throws), so those are skipped.
        private static Window? ResolveOwner(Application app, Window? owner)
        {
            if (IsUsable(owner))
            {
                return owner;
            }

            Window? active = app.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && IsUsable(w));
            if (active != null)
            {
                return active;
            }

            return IsUsable(app.MainWindow) ? app.MainWindow : null;
        }

        private static bool IsUsable(Window? window) =>
            window is { IsLoaded: true, IsVisible: true };
    }
}
