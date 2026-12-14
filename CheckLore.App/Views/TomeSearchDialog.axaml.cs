using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using CheckLore.App.Services;
using CheckLore.App.ViewModels;
using CheckLore.Core.Services;

namespace CheckLore.App.Views;

public partial class TomeSearchDialog : Window
{
    private readonly MainWindowViewModel _vm;
    private List<TomeService.TomeListItem> _all = new();
    private List<TomeService.TomeListItem> _filtered = new();

    public TomeSearchDialog()
    {
        InitializeComponent();
        CheckLore.App.Services.SpellCheckTextBoxHelper.AttachToWindow(this);
        _vm = null!;
    }

    public TomeSearchDialog(MainWindowViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        _all = _vm.TomeService.ListAll(_vm.BoardService);
        _filtered = _all.ToList();
        Render();

        QueryBox.TextChanged += (_, _) => ApplyFilter();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { e.Handled = true; Close(); }
            if (e.Key == Key.Enter) { e.Handled = true; OpenSelected(); }
        };
        Opened += (_, _) => QueryBox.Focus();
    }

    private void ApplyFilter()
    {
        var q = (QueryBox.Text ?? "").Trim();
        if (q.Length == 0)
        {
            _filtered = _all.ToList();
            Render();
            return;
        }

        var ql = q.ToLowerInvariant();
        _filtered = _all.Where(t =>
        {
            if ((t.Title ?? "").ToLowerInvariant().Contains(ql)) return true;
            try
            {
                var tome = _vm.TomeService.Read(t.FilePath);
                if (tome?.Content == null) return false;
                var plain = TomeService.PlainText(tome.Content, 0);
                return plain.ToLowerInvariant().Contains(ql);
            }
            catch { return false; }
        }).ToList();
        Render();
    }

    private void Render()
    {
        ResultsList.ItemsSource = _filtered.Select(t =>
        {
            var boards = t.LinkedBoards.Count > 0
                ? Loc.F("ts_linked", string.Join(", ", t.LinkedBoards.Select(b => b.Name)))
                : "";
            return Loc.F("ts_meta", t.Title, Math.Max(1, t.Chars), boards);
        }).ToList();

        if (_filtered.Count > 0 && ResultsList.SelectedIndex < 0)
            ResultsList.SelectedIndex = 0;
    }

    private void OpenSelected()
    {
        if (ResultsList.SelectedIndex < 0 || ResultsList.SelectedIndex >= _filtered.Count) return;
        var item = _filtered[ResultsList.SelectedIndex];

        var owner = Owner as Window ?? this;
        var win = new TomeWindow(_vm, item.FilePath);
        win.Show(owner);
        Close();
    }

    private void OnOpen(object? sender, RoutedEventArgs e) => OpenSelected();
    private void OnClose(object? sender, RoutedEventArgs e) => Close();
    private void OnResultDoubleTapped(object? sender, TappedEventArgs e) => OpenSelected();
}
