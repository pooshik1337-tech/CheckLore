using System;
using Avalonia.Controls;
using CheckLore.App.ViewModels;
using CheckLore.Core.Models;

namespace CheckLore.App.Views;

public partial class BoardView : UserControl
{
    private Board? _attachedBoard;
    private MainWindowViewModel? _subscribedVm;
    private readonly BoardCanvas? _canvas;

    public BoardCanvas? Canvas => _canvas;

    public event EventHandler? SelectionChanged;
    public event EventHandler<double>? ZoomChanged;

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
            _canvas.SelectionChanged += (_, _) => SelectionChanged?.Invoke(this, EventArgs.Empty);
            _canvas.ZoomChanged += (_, zoom) => ZoomChanged?.Invoke(this, zoom);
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
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
