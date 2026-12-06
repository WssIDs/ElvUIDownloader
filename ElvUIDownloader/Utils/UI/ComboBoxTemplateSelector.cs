using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ElvUIDownloader.Utils.UI;

public class ComboBoxTemplateSelector : DataTemplateSelector
{
    public DataTemplate? SelectedItemTemplate { get; set; }
    public DataTemplate? DropDownItemTemplate { get; set; }

    public override DataTemplate? SelectTemplate(object? item, DependencyObject container)
    {
        // Поднимаемся вверх по визуальному дереву от контейнера
        DependencyObject? parent = container;
        while (parent != null && parent is not ComboBoxItem && parent is not ComboBox)
        {
            parent = VisualTreeHelper.GetParent(parent);
        }

        // Если нашли ComboBoxItem — мы внутри выпадающего списка
        if (parent is ComboBoxItem)
        {
            return DropDownItemTemplate;
        }

        // Иначе — мы в закрытой области (SelectionBox)
        return SelectedItemTemplate;
    }
}