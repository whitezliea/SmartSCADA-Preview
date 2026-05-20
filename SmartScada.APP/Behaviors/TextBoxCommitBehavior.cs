using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace SmartScada.App.Behaviors;

public static class TextBoxCommitBehavior
{
    public static readonly DependencyProperty CommitOnEnterProperty =
        DependencyProperty.RegisterAttached(
            "CommitOnEnter",
            typeof(bool),
            typeof(TextBoxCommitBehavior),
            new PropertyMetadata(false, OnCommitOnEnterChanged));

    public static bool GetCommitOnEnter(DependencyObject obj) =>
        (bool)obj.GetValue(CommitOnEnterProperty);

    public static void SetCommitOnEnter(DependencyObject obj, bool value) =>
        obj.SetValue(CommitOnEnterProperty, value);

    private static void OnCommitOnEnterChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TextBox textBox && (bool)e.NewValue)
        {
            textBox.KeyDown += (_, args) =>
            {
                if (args.Key == Key.Enter)
                {
                    BindingExpression? binding = textBox.GetBindingExpression(TextBox.TextProperty);
                    binding?.UpdateSource();
                }
            };
        }
    }
}
