using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace MediaScoutUtils.Dialogs
{
    // Reusable modal picker shared by the Movie Stub and TV Show Stub tabs' "Query TMDB/TVDB..."
    // buttons, so the search-results UI isn't duplicated between the two.
    internal partial class SearchResultsDialog : Form
    {
        private readonly List<(string Display, object Tag)> _items;

        private SearchResultsDialog(string title, IReadOnlyList<(string Display, object Tag)> items)
        {
            InitializeComponent();
            Text = title;
            _items = items.ToList();

            foreach ((string display, object _) in _items)
            {
                lstResults.Items.Add(display);
            }

            if (lstResults.Items.Count > 0)
            {
                lstResults.SelectedIndex = 0;
            }
        }

        private object? SelectedTag => lstResults.SelectedIndex >= 0 ? _items[lstResults.SelectedIndex].Tag : null;

        public static object? Show(IWin32Window owner, string title, IReadOnlyList<(string Display, object Tag)> items)
        {
            if (items.Count == 0)
            {
                MessageBox.Show(owner, "No matches found.", title, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return null;
            }

            using SearchResultsDialog dialog = new(title, items);
            return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.SelectedTag : null;
        }

        private void lstResults_DoubleClick(object sender, EventArgs e)
        {
            if (lstResults.SelectedIndex >= 0)
            {
                DialogResult = DialogResult.OK;
                Close();
            }
        }

        private void lstResults_SelectedIndexChanged(object sender, EventArgs e)
        {
            btnOK.Enabled = lstResults.SelectedIndex >= 0;
        }
    }
}
