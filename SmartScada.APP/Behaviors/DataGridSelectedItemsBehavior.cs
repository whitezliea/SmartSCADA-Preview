using System.Collections;
using System.Windows;
using System.Windows.Controls;

namespace SmartScada.App.Behaviors;

public static class DataGridSelectedItemsBehavior
{
    public static readonly DependencyProperty SelectedItemsProperty =
        DependencyProperty.RegisterAttached(
            "SelectedItems",
            typeof(IList),
            typeof(DataGridSelectedItemsBehavior),
            new PropertyMetadata(null, OnSelectedItemsChanged));

    public static IList GetSelectedItems(DependencyObject obj) =>
        (IList)obj.GetValue(SelectedItemsProperty);

    public static void SetSelectedItems(DependencyObject obj, IList value) =>
        obj.SetValue(SelectedItemsProperty, value);

    private static void OnSelectedItemsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is DataGrid dataGrid)
        {
            dataGrid.SelectionChanged += (_, _) =>
            {
                var list = GetSelectedItems(dataGrid);
                if (list is not null)
                {
                    list.Clear();
                    foreach (var item in dataGrid.SelectedItems)
                        list.Add(item);
                }
            };
        }
    }
}
