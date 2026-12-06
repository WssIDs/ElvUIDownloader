using System.Windows.Controls;
using ElvUIDownloader.Views.Base;

namespace ElvUIDownloader.Views;

public partial class AddProfileView : BaseView
{
    public AddProfileView()
    {
        InitializeComponent();
    }

    private void Selector_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count != 1 || sender is not ListView listView) return;
        listView.SelectedItem = null;
        listView.SelectedIndex = -1;
    }
}