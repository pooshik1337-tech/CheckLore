using Avalonia.Controls;
using Avalonia.Interactivity;

namespace CheckLore.App.Views;

public partial class TomeTypeDialog : Window
{
    public string SelectedType { get; private set; } = "markdown";

    public TomeTypeDialog() : this("markdown") { }

    public TomeTypeDialog(string initialType)
    {
        InitializeComponent();
        CheckLore.App.Services.SpellCheckTextBoxHelper.AttachToWindow(this);
        var box = this.FindControl<ComboBox>("TypeBox")!;
        var normalized = string.Equals(initialType, "checklist", System.StringComparison.OrdinalIgnoreCase) ? "markdown" : initialType;
        var idx = 1;
        for (var i = 0; i < box.Items.Count; i++)
        {
            if (box.Items[i] is ComboBoxItem it && string.Equals(it.Tag as string, normalized, System.StringComparison.OrdinalIgnoreCase))
            { idx = i; break; }
        }
        box.SelectedIndex = idx;
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
    private void OnOk(object? sender, RoutedEventArgs e)
    {
        var box = this.FindControl<ComboBox>("TypeBox");
        if (box?.SelectedItem is ComboBoxItem it) SelectedType = it.Tag as string ?? "markdown";
        Close(SelectedType);
    }
}
