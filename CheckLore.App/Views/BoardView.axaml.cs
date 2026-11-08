using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using CheckLore.App.ViewModels;
using CheckLore.Core.Models;

namespace CheckLore.App.Views;

public partial class BoardView : UserControl
{
    private Board? _attachedBoard;
    private MainWindowViewModel? _subscribedVm;
    private BoardCanvas? _canvas;

    public BoardView()
    {
        InitializeComponent();

        DataContextChanged += OnDataContextChanged;
        AttachedToVisualTree += (_, _) => TryAttach();

        _canvas = this.FindControl<BoardCanvas>("CanvasCtl");
        if (_canvas != null)
        {
            _canvas.BoardChanged += (_, _) => _subscribedVm?.MarkDirty();
            _canvas.SaveRequested += (_, _) => _subscribedVm?.SaveCurrentBoard();
        }
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;

        if (_subscribedVm != null)
            _subscribedVm.PropertyChanged -= OnVmPropertyChanged;

        _subscribedVm = vm;
        vm.PropertyChanged += OnVmPropertyChanged;
        TryAttach();
    }

    private void OnVmPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainWindowViewModel.CurrentBoard))
            TryAttach();
    }

    private void TryAttach()
    {
        if (DataContext is not MainWindowViewModel vm) return;
        if (_canvas == null) return;

        if (!ReferenceEquals(vm.CurrentBoard, _attachedBoard))
        {
            _attachedBoard = vm.CurrentBoard;
            _canvas.SetBoard(vm.CurrentBoard, vm);
        }
    }

    private async void OnSwitchBoardClick(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is not Window owner) return;
        if (DataContext is not MainWindowViewModel vm) return;

        var dlg = new BrowseBoardsDialog(vm.BoardService);
        var result = await dlg.ShowDialog<bool?>(owner);

        if (result == true && dlg.OpenRequested && !string.IsNullOrEmpty(dlg.SelectedBoardId))
            vm.TryOpenBoard(dlg.SelectedBoardId);
    }

    private void OnSaveClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm)
            vm.SaveCurrentBoard();
    }
}
