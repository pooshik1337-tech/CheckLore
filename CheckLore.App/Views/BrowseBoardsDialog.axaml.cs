using System;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using CheckLore.App.ViewModels;
using CheckLore.Core.Services;
using CheckLore.App.Services;

namespace CheckLore.App.Views;

public partial class BrowseBoardsDialog : Window
{
    private readonly BoardService _boards;
    private readonly ObservableCollection<BoardRowVm> _rows = new();

    public string? SelectedBoardId { get; private set; }
    public bool OpenRequested { get; private set; }
    public bool CreateRequested { get; private set; }

    public BrowseBoardsDialog() : this(new BoardService(
        new WorkspaceService(), new StateService(new WorkspaceService())))
    { }

    public BrowseBoardsDialog(BoardService boards)
    {
        _boards = boards;
        InitializeComponent();
        CheckLore.App.Services.SpellCheckTextBoxHelper.AttachToWindow(this);

        var list = this.FindControl<ListBox>("BoardsList");
        if (list != null)
        {
            list.ItemsSource = _rows;
            list.DoubleTapped += (_, _) => OnOpenClick(null, new RoutedEventArgs());
        }

        Reload();
    }

    private void Reload()
    {
        _rows.Clear();
        foreach (var b in _boards.List())
        {
            var dt = new DateTime(b.UpdatedAt, DateTimeKind.Utc).ToLocalTime();
            _rows.Add(new BoardRowVm
            {
                Id = b.Id,
                Name = b.Name,
                Meta = Loc.F("browse_meta", $"{dt:dd.MM.yyyy HH:mm}", b.ItemsCount),
            });
        }
    }

    private void OnOpenClick(object? sender, RoutedEventArgs e)
    {
        var list = this.FindControl<ListBox>("BoardsList");
        if (list?.SelectedItem is BoardRowVm row)
        {
            SelectedBoardId = row.Id;
            OpenRequested = true;
            Close(true);
        }
    }

    private void OnCreateClick(object? sender, RoutedEventArgs e)
    {
        CreateRequested = true;
        Close(true);
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);

    private async void OnRenameClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string id) return;
        var current = _rows.FirstOrDefault(r => r.Id == id)?.Name ?? "";

        var dlg = new RenamePromptDialog(current);
        var ok = await dlg.ShowDialog<bool?>(this);
        if (ok == true && !string.IsNullOrWhiteSpace(dlg.NewName))
        {
            _boards.Rename(id, dlg.NewName);
            Reload();
        }
    }

    private async void OnDeleteClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string id) return;
        var name = _rows.FirstOrDefault(r => r.Id == id)?.Name ?? Loc.T("board_generic");
        var res = await MessageBoxHelper.ConfirmAsync(this,
            Loc.T("browse_delete_title"),
            Loc.F("browse_delete_msg", name));
        if (!res) return;
        _boards.Delete(id);
        Reload();
    }
}
