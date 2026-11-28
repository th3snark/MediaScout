using System.Windows.Controls;

namespace ServiceTestWpfApp.Extensions
{
    public static class ListBoxExtensions
    {
        public static void ScrollToTop(this ListBox listBox)
        {
            if (listBox.Items.Count > 0)
                listBox.ScrollIntoView(listBox.Items[0]);
        }
    }
}
