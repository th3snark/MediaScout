using System;
using System.Windows;
using System.Windows.Controls;

namespace MediaScout.Controls
{
    public partial class RevealableSecretUserControl : UserControl
    {
        private bool _suppressEvents;
        private bool _isRevealed;
        private bool _typing;

        public event EventHandler? ValueChanged;

        public RevealableSecretUserControl()
        {
            InitializeComponent();
            GotFocus += RevealableSecretUserControl_GotFocus;
        }

        // A Label's Target=/access key only moves focus onto this UserControl itself, not into
        // either overlapping child - redirect to whichever of pwdValue/txtValue is currently visible
        // so Alt+<mnemonic> (and Tab) actually lands the caret in the field.
        private void RevealableSecretUserControl_GotFocus(object sender, RoutedEventArgs e)
        {
            if (e.OriginalSource == this)
            {
                (_isRevealed ? (Control)txtValue : pwdValue).Focus();
            }
        }

        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
            nameof(Value), typeof(string), typeof(RevealableSecretUserControl),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

        public static readonly DependencyProperty IsRevealedProperty = DependencyProperty.Register(
            nameof(IsRevealed), typeof(bool), typeof(RevealableSecretUserControl),
            new PropertyMetadata(false, OnIsRevealedChanged));

        /// <summary>The secret itself, bindable.</summary>
        public string Value
        {
            get => (string)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value ?? string.Empty);
        }

        /// <summary>True shows the secret as text; false masks it.</summary>
        public bool IsRevealed
        {
            get => (bool)GetValue(IsRevealedProperty);
            set => SetValue(IsRevealedProperty, value);
        }

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            RevealableSecretUserControl control = (RevealableSecretUserControl)d;
            if (control._typing)
            {
                return; // the change came from the boxes themselves
            }

            control._suppressEvents = true;
            string value = (string?)e.NewValue ?? string.Empty;
            control.pwdValue.Password = value;
            control.txtValue.Text = value;
            control._suppressEvents = false;
        }

        private static void OnIsRevealedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            RevealableSecretUserControl control = (RevealableSecretUserControl)d;
            bool revealed = (bool)e.NewValue;
            control._isRevealed = revealed;
            control._suppressEvents = true;
            if (revealed)
            {
                control.txtValue.Text = control.pwdValue.Password;
            }
            else
            {
                control.pwdValue.Password = control.txtValue.Text;
            }

            control.txtValue.Visibility = revealed ? Visibility.Visible : Visibility.Collapsed;
            control.pwdValue.Visibility = revealed ? Visibility.Collapsed : Visibility.Visible;
            control._suppressEvents = false;
        }

        // What the user types reaches Value (and so a binding) without being written back into the boxes, which would move the caret.
        private void TypedInto(string text)
        {
            _typing = true;
            try
            {
                SetCurrentValue(ValueProperty, text);
            }
            finally
            {
                _typing = false;
            }

            ValueChanged?.Invoke(this, EventArgs.Empty);
        }

        private void pwdValue_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (_suppressEvents) return;
            TypedInto(pwdValue.Password);
        }

        private void txtValue_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_suppressEvents) return;
            TypedInto(txtValue.Text);
        }
    }
}
