using System.Windows;
using System.Windows.Controls;
using MediaScout.Enums;

namespace MediaScout.Controls
{
    public partial class GalleryViewModeSwitcher : UserControl
    {
        public static readonly DependencyProperty SelectedModeProperty = DependencyProperty.Register(
            nameof(SelectedMode), typeof(GalleryViewMode), typeof(GalleryViewModeSwitcher),
            new FrameworkPropertyMetadata(GalleryViewMode.LargeIcons, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public GalleryViewModeSwitcher()
        {
            InitializeComponent();
        }

        public GalleryViewMode SelectedMode
        {
            get { return (GalleryViewMode)GetValue(SelectedModeProperty); }
            set { SetValue(SelectedModeProperty, value); }
        }
    }
}
