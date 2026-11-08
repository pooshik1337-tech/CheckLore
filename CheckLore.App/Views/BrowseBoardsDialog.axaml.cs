using System;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using CheckLore.App.ViewModels;
using CheckLore.Core.Services;
using MsBox.Avalonia;
using MsBox.Avalonia.Enums;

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
                Meta = $"{dt:dd.MM.yyyy HH:mm} · {b.ItemsCount} карточек",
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
        var name = _rows.FirstOrDefault(r => r.Id == id)?.Name ?? "доску";
        var res = await MessageBoxManager.GetMessageBoxStandard(
            "Удалить доску?",
            $"Доска «{name}» будет удалена.\nЭто действие нельзя отменить.",
            ButtonEnum.YesNo).ShowWindowDialogAsync(this);
        if (res != ButtonResult.Yes) return;
        _boards.Delete(id);
        Reload();
    }
}
