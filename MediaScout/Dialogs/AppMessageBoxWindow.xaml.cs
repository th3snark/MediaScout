using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace MediaScout
{
    /// <summary>
    /// The window behind <see cref="Helpers.AppMessageBox"/>: a themed stand-in for the Windows message box that takes the same
    /// <see cref="MessageBoxButton"/> / <see cref="MessageBoxImage"/> / <see cref="MessageBoxResult"/> / <see cref="MessageBoxOptions"/>.
    /// Use <c>AppMessageBox.Show</c>, not this class directly.
    /// </summary>
    public partial class AppMessageBoxWindow : Window
    {
        private readonly MessageBoxResult _escapeResult;
        private readonly bool _canClose;
        private bool _finished;

        /// <summary>The button the user chose (or the Escape / close result).</summary>
        public MessageBoxResult Result { get; private set; }

        /// <summary>Whether the optional tick box was ticked (false when there is none).</summary>
        public bool IsCheckBoxChecked => chkOption.IsChecked == true;

        /// <param name="checkBoxText">The label of a tick box shown at the left of the buttons, or null for none.</param>
        public AppMessageBoxWindow(string text, string caption, MessageBoxButton button, MessageBoxImage icon, MessageBoxResult defaultResult, MessageBoxOptions options, string? checkBoxText = null)
        {
            InitializeComponent();

            if (!string.IsNullOrEmpty(checkBoxText))
            {
                chkOption.Content = checkBoxText;
                chkOption.Visibility = Visibility.Visible;
            }

            if (!string.IsNullOrEmpty(caption))
            {
                Title = caption;
            }

            txtMessage.Text = text ?? string.Empty;
            ApplyIcon(icon);

            if ((options & MessageBoxOptions.RtlReading) != 0)
            {
                FlowDirection = FlowDirection.RightToLeft;
            }

            if ((options & MessageBoxOptions.RightAlign) != 0)
            {
                txtMessage.TextAlignment = TextAlignment.Right;
            }

            List<MessageBoxResult> results = ResultsFor(button);
            _escapeResult = EscapeResultFor(button);
            _canClose = _escapeResult != MessageBoxResult.None;
            Result = _escapeResult;

            // Windows focuses the requested default if that button exists, otherwise the first one.
            MessageBoxResult initial = results.Contains(defaultResult) ? defaultResult : results[0];
            Button? focusTarget = null;
            foreach (MessageBoxResult result in results)
            {
                Button b = CreateButton(result);
                if (result == initial)
                {
                    b.IsDefault = true;
                    focusTarget = b;
                }

                pnlButtons.Children.Add(b);
            }

            Loaded += (_, _) =>
            {
                focusTarget?.Focus();
                if (!_canClose)
                {
                    DisableCloseButton();
                }
            };
        }

        /// <summary>The buttons a <see cref="MessageBoxButton"/> shows, left to right, as Windows orders them.</summary>
        internal static List<MessageBoxResult> ResultsFor(MessageBoxButton button) => button switch
        {
            MessageBoxButton.OKCancel => [MessageBoxResult.OK, MessageBoxResult.Cancel],
            MessageBoxButton.YesNo => [MessageBoxResult.Yes, MessageBoxResult.No],
            MessageBoxButton.YesNoCancel => [MessageBoxResult.Yes, MessageBoxResult.No, MessageBoxResult.Cancel],
            _ => [MessageBoxResult.OK],
        };

        /// <summary>
        /// What Esc / the close box returns: Cancel when there is a Cancel button, OK for an OK-only box, and None for Yes/No,
        /// which Windows cannot be dismissed without answering.
        /// </summary>
        internal static MessageBoxResult EscapeResultFor(MessageBoxButton button) => button switch
        {
            MessageBoxButton.OK => MessageBoxResult.OK,
            MessageBoxButton.OKCancel or MessageBoxButton.YesNoCancel => MessageBoxResult.Cancel,
            _ => MessageBoxResult.None,
        };

        /// <summary>The glyph, colour resource key and system sound for an icon; Windows treats several enum values as aliases.</summary>
        internal static (string? Glyph, string BrushKey, SystemSound Sound) StyleFor(MessageBoxImage icon) => icon switch
        {
            MessageBoxImage.Error => ("", "AppErrorBrush", SystemSounds.Hand),
            MessageBoxImage.Warning => ("", "AppAccentBrush", SystemSounds.Exclamation),
            MessageBoxImage.Question => ("", "AppForegroundBrush", SystemSounds.Question),
            MessageBoxImage.Information => ("", "AppForegroundBrush", SystemSounds.Asterisk),
            _ => (null, "AppForegroundBrush", SystemSounds.Beep),
        };

        private void ApplyIcon(MessageBoxImage icon)
        {
            (string? glyph, string brushKey, _) = StyleFor(icon);
            if (glyph != null)
            {
                txtIcon.Text = glyph;
                txtIcon.Foreground = (Brush)FindResource(brushKey);
                txtIcon.Visibility = Visibility.Visible;
            }
        }

        /// <summary>Plays the system sound Windows plays for the icon (called by <see cref="Helpers.AppMessageBox"/> only when it really shows the box).</summary>
        internal static void PlaySound(MessageBoxImage icon)
        {
            try
            {
                StyleFor(icon).Sound.Play();
            }
            catch (Exception)
            {
                // No audio device: the box still works.
            }
        }

        private Button CreateButton(MessageBoxResult result)
        {
            string name = result.ToString();
            Button button = new()
            {
                Content = "_" + name, // access key, as Windows gives "&Yes" / "&No"
                Width = 90,
                Height = 24,
                Margin = pnlButtons.Children.Count == 0 ? default : new Thickness(8, 0, 0, 0),
                Style = (Style)FindResource("AppButtonStyle"),
            };
            AutomationProperties.SetAutomationId(button, "MessageBox." + name);
            AutomationProperties.SetName(button, name); // UI tests find "Yes", not "_Yes"
            button.Click += (_, _) => Finish(result);
            return button;
        }

        private void Finish(MessageBoxResult result)
        {
            Result = result;
            _finished = true;
            Close();
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            if (e.Key == Key.Escape && _canClose)
            {
                e.Handled = true;
                Finish(_escapeResult);
                return;
            }

            if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control)
            {
                // Like the system box: Ctrl+C copies the whole box as text.
                e.Handled = true;
                try
                {
                    Clipboard.SetText($"---------------------------\r\n{Title}\r\n---------------------------\r\n{txtMessage.Text}\r\n---------------------------");
                }
                catch (COMException)
                {
                    // Clipboard busy: nothing to do.
                }

                return;
            }

            base.OnPreviewKeyDown(e);
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (!_finished)
            {
                if (_canClose)
                {
                    Result = _escapeResult; // the close box / Alt+F4
                }
                else
                {
                    e.Cancel = true; // a Yes/No box must be answered
                    return;
                }
            }

            base.OnClosing(e);
        }

        private const uint ScClose = 0xF060;
        private const uint MfGrayed = 0x1;
        private const uint MfByCommand = 0x0;

        [DllImport("user32.dll")]
        private static extern IntPtr GetSystemMenu(IntPtr hWnd, bool bRevert);

        [DllImport("user32.dll")]
        private static extern bool EnableMenuItem(IntPtr hMenu, uint uIDEnableItem, uint uEnable);

        // Greys the title-bar close box, as Windows does for a Yes/No message box.
        private void DisableCloseButton()
        {
            IntPtr handle = new WindowInteropHelper(this).Handle;
            if (handle != IntPtr.Zero)
            {
                IntPtr menu = GetSystemMenu(handle, false);
                if (menu != IntPtr.Zero)
                {
                    _ = EnableMenuItem(menu, ScClose, MfByCommand | MfGrayed);
                }
            }
        }
    }
}
