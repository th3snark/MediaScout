using System.Windows;
using System.Windows.Controls;

namespace MediaScout.Helpers
{
    /// <summary>
    /// Picks one template for the closed box of a <see cref="ComboBox"/> and another for the items in its dropdown, so the
    /// closed box can stay one row tall while the list shows more detail. The item's presenter is templated by the ComboBox
    /// itself in the closed box and by a ComboBoxItem in the list.
    /// </summary>
    public class SelectionBoxTemplateSelector : DataTemplateSelector
    {
        public DataTemplate? SelectionBoxTemplate { get; set; }

        public DataTemplate? ItemTemplate { get; set; }

        public override DataTemplate? SelectTemplate(object item, DependencyObject container) =>
            container is FrameworkElement { TemplatedParent: ComboBox } ? SelectionBoxTemplate : ItemTemplate;
    }
}
