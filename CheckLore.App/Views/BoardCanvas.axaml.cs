using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using CheckLore.App.ViewModels;
using CheckLore.App.Services;
using CheckLore.Core.Models;
using SkiaSharp;

namespace CheckLore.App.Views;

public enum BoardTool
{
    Select,
    Pan,
    Zoom,
    Note,
    Paragraph,
    Tome,
    Checklist,
    Link,
    Frame,
    Image,
}

public enum BoardSnapMode
{
    Off,
    Grid,
    Magnet,
}

public sealed class BoardFilterState
{
    public string Type { get; set; } = "";
    public string Tag { get; set; } = "";
    public string Author { get; set; } = "";
    public string Deadline { get; set; } = "";

    public bool IsActive =>
        !string.IsNullOrWhiteSpace(Type) ||
        !string.IsNullOrWhiteSpace(Tag) ||
        !string.IsNullOrWhiteSpace(Author) ||
        !string.IsNullOrWhiteSpace(Deadline);
}

public partial class BoardCanvas : UserControl
{
    private Board? _board;
    private MainWindowViewModel? _appVm;

    private double _zoom = 1.0;
    private Point _offset = new(0, 0);

    private readonly List<CardItemVm> _vms = new();
    private readonly Dictionary<string, Control> _controlsById = new();
    private readonly Dictionary<string, NoteWindow> _openNoteWindows = new();
    private readonly Dictionary<string, FolderWindow> _openFolderWindows = new();
    private string? _dropTargetFolderId;
    private readonly HashSet<string> _selected = new();
    private readonly List<CardItem> _clipboard = new();
    private string? _linkAnchorId;
    private string? _linkColorPreview;
    private int _topZIndex;

    private readonly List<string> _undoHistory = new();
    private readonly List<string> _redoHistory = new();
    private string? _lastSnapshot;
    private bool _restoring;

    private BoardTool _tool = BoardTool.Select;
    private BoardSnapMode _snapMode = BoardSnapMode.Off;
    private const double GridStep = 50;

    private string _searchQuery = "";
    private readonly List<string> _searchMatches = new();
    private int _searchIndex = -1;
    private BoardFilterState _filters = new();

    private bool _isPanning;
    private Point _panStart;
    private Point _panStartOffset;

    private bool _isMarquee;
    private Point _marqueeStart;

    private Point? _lastContextBoardPoint;

    private Canvas _canvasRoot = null!;
    private Canvas _framesLayer = null!;
    private Canvas _cardsLayer = null!;
    private LinksLayer _linksLayer = null!;
    private Border _marqueeRect = null!;
    private Border _boardSurface = null!;
    private Border? _patternLayer;

    private const double InfiniteSize = 100000;

    public double ZoomLevel => _zoom;
    public BoardTool ActiveTool => _tool;
    public bool CanUndo => _undoHistory.Count > 0;
    public bool CanRedo => _redoHistory.Count > 0;

    public event EventHandler? BoardChanged;
    public event EventHandler? SelectionChanged;
    public event EventHandler? SaveRequested;
    public event EventHandler<double>? ZoomChanged;
    public event EventHandler? HistoryChanged;
    public event EventHandler<BoardTool>? ToolChanged;
    public event EventHandler? SearchChanged;
    public event EventHandler? FiltersChanged;

    public BoardCanvas()
    {
        InitializeComponent();

        _canvasRoot = this.FindControl<Canvas>("CanvasRoot")!;
        _framesLayer = this.FindControl<Canvas>("FramesLayer")!;
        _cardsLayer = this.FindControl<Canvas>("CardsLayer")!;
        _linksLayer = this.FindControl<LinksLayer>("LinksLayerEl")!;
        _marqueeRect = this.FindControl<Border>("MarqueeRect")!;
        _boardSurface = this.FindControl<Border>("BoardSurface")!;
        _patternLayer = this.FindControl<Border>("PatternLayer");

        Focusable = true;

        PointerPressed += OnPointerPressed;
        PointerMoved += OnPointerMoved;
        PointerReleased += OnPointerReleased;
        PointerCaptureLost += OnPointerCaptureLost;
        PointerWheelChanged += OnPointerWheel;
        KeyDown += OnKeyDown;

        _canvasRoot.ContextRequested += OnContextRequested;
        // Фолбэк: на большом/трансформированном холсте ContextRequested
        // может приходить не от CanvasRoot (или не приходить вовсе в удалённых
        // областях). Обработка на уровне BoardCanvas даёт стабильный ПКМ везде.
        AddHandler(ContextRequestedEvent, OnContextRequested, RoutingStrategies.Bubble, handledEventsToo: false);

        ThemeService.ThemeChanged += OnThemeChanged;
        DetachedFromVisualTree += (_, _) => ThemeService.ThemeChanged -= OnThemeChanged;
    }

    private void OnThemeChanged()
    {
        try
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                _svgPatternCache.Clear();
                ApplyBoardBackground(_appVm?.Settings?.BoardBackground ?? "none");
                RefreshVisuals();
                RefreshFolderPreviews();
                foreach (var w in _openFolderWindows.Values) { try { w.RefreshContents(); } catch { } }
            });
        }
        catch { }
    }

    public void SetBoard(Board? board, MainWindowViewModel? appVm = null)
    {
        CloseAllFolderWindows();
        _board = board;
        _appVm = appVm;

        _selected.Clear();
        _linkAnchorId = null;
        _vms.Clear();
        _controlsById.Clear();
        _undoHistory.Clear();
        _redoHistory.Clear();

        _boardSurface.Width = InfiniteSize;
        _boardSurface.Height = InfiniteSize;
        _canvasRoot.Width = InfiniteSize;
        _canvasRoot.Height = InfiniteSize;

        _searchQuery = "";
        _searchMatches.Clear();
        _searchIndex = -1;
        _filters = new BoardFilterState();

        RebuildCards();
        UpdateLinks();

        _zoom = 1.0;
        _offset = new Point(0, 0);
        ApplyTransform();
        _lastSnapshot = Snapshot();
        ApplyBoardBackground(_appVm?.Settings?.BoardBackground ?? "none");

        SetTool(BoardTool.Select);
        NotifySelectionChanged();
        HistoryChanged?.Invoke(this, EventArgs.Empty);
        SearchChanged?.Invoke(this, EventArgs.Empty);
        FiltersChanged?.Invoke(this, EventArgs.Empty);

        // показать всю доску с отступом от краёв при открытии
        Avalonia.Threading.Dispatcher.UIThread.Post(() => FitToView(100), Avalonia.Threading.DispatcherPriority.Loaded);
    }

    public void SetTool(BoardTool tool)
    {
        _tool = tool;
        Cursor = tool switch
        {
            BoardTool.Pan => new Cursor(StandardCursorType.Hand),
            BoardTool.Select => Cursor.Default,
            _ => new Cursor(StandardCursorType.Cross),
        };
        ToolChanged?.Invoke(this, tool);
    }

    public BoardSnapMode SnapMode => _snapMode;

    public BoardSnapMode CycleSnapMode()
    {
        _snapMode = _snapMode switch
        {
            BoardSnapMode.Off => BoardSnapMode.Grid,
            BoardSnapMode.Grid => BoardSnapMode.Magnet,
            _ => BoardSnapMode.Off,
        };
        return _snapMode;
    }

    public void SetSnapMode(BoardSnapMode mode) => _snapMode = mode;

    private Point ApplySnap(Point position, CardItem moving)
    {
        if (_snapMode == BoardSnapMode.Off || _board == null) return position;

        if (_snapMode == BoardSnapMode.Grid)
        {
            return new Point(
                Math.Round(position.X / GridStep) * GridStep,
                Math.Round(position.Y / GridStep) * GridStep);
        }

        // Магнит: выравнивание краёв и центров по другим объектам в радиусе 8 px.
        const double threshold = 8;
        var x = position.X;
        var y = position.Y;
        var w = moving.W;
        var h = moving.H;

        double? bestDx = null;
        double? bestDy = null;

        foreach (var other in _board.Items)
        {
            if (ReferenceEquals(other, moving)) continue;
            if (other.Type == "frame") continue;

            var ox = other.X;
            var oy = other.Y;
            var ox2 = other.X + other.W;
            var oy2 = other.Y + other.H;
            var ocx = other.X + other.W / 2;
            var ocy = other.Y + other.H / 2;

            foreach (var (mine, theirs) in new (double, double)[]
                     {
                         (x, ox), (x + w, ox2), (x + w / 2, ocx),
                         (x, ox2), (x + w, ox),
                     })
            {
                var d = theirs - mine;
                if (Math.Abs(d) <= threshold && (bestDx is null || Math.Abs(d) < Math.Abs(bestDx.Value)))
                    bestDx = d;
            }

            foreach (var (mine, theirs) in new (double, double)[]
                     {
                         (y, oy), (y + h, oy2), (y + h / 2, ocy),
                         (y, oy2), (y + h, oy),
                     })
            {
                var d = theirs - mine;
                if (Math.Abs(d) <= threshold && (bestDy is null || Math.Abs(d) < Math.Abs(bestDy.Value)))
                    bestDy = d;
            }
        }

        return new Point(x + (bestDx ?? 0), y + (bestDy ?? 0));
    }

    public void RefreshItem(CardItem item)
    {
        var vm = _vms.FirstOrDefault(v => v.Id == item.Id);
        vm?.Refresh();

        if (_controlsById.TryGetValue(item.Id, out var ctl))
        {
            if (ctl is CardControl card) card.ApplyState();
            else if (ctl is FrameControl frame) frame.ApplyState();
        }

        UpdateLinks();
    }

    public void RefreshVisuals()
    {
        foreach (var vm in _vms) vm.Refresh();
        foreach (var (id, ctl) in _controlsById)
        {
            if (ctl is CardControl card) card.ApplyState();
            else if (ctl is FrameControl frame) frame.ApplyState();
        }
        UpdateLinks();
        UpdateCollapsedFrameVisibility();
        ApplySearchClasses();
        if (IsFilterActive) ApplyFilters();
    }

    public void DeleteSelectedItem()
    {
        if (SelectedItem is { } item) DeleteItem(item);
    }

    public void DuplicateSelectedItem()
    {
        if (SelectedItem is { } item) DuplicateItem(item);
    }

    public Task OpenSelectedAsync()
    {
        var item = SelectedItem;
        if (item == null) return Task.CompletedTask;

        var vm = _vms.FirstOrDefault(v => v.Id == item.Id);
        return vm == null ? Task.CompletedTask : OpenItemAsync(vm);
    }

    public async Task ReplaceSelectedImageAsync()
    {
        if (SelectedItem is not { } item || item.Type != "image") return;

        var vm = _vms.FirstOrDefault(v => v.Id == item.Id);
        if (vm == null) return;

        await PickImageForItemAsync(vm);
    }

    public void CreateItemAtViewportCenter(string type)
    {
        var boardPoint = ScreenToBoard(new Point(Bounds.Width / 2, Bounds.Height / 2));
        if (type == "tome") _ = CreateTomeAsync(boardPoint);
        else if (type == "image") _ = AddImageAsync(boardPoint);
        else CreateCard(type, boardPoint);
    }

    /// <summary>
    /// Создать заметку из другого представления (календарь/канбан): карточка
    /// сразу получает нужный срок или статус. При pendingPlacement=true — попадает
    /// в «неразмещённые» и ждёт перетаскивания на доску.
    /// </summary>
    public CardItem? CreateNoteOnBoard(string? status = null, string? deadline = null,
        bool openEditor = false, string? title = null, bool pendingPlacement = false)
    {
        if (_board == null) return null;

        var offset = (_board.Items.Count(i => i.Type == "note") % 12) * 28.0;
        var at = new Point(260 + offset, 200 + offset);
        var item = CreateCard("note", at, status: status, deadline: deadline,
            openEditor: openEditor, title: title, pendingPlacement: pendingPlacement);
        if (item != null) _appVm?.SaveCurrentBoard(showStatus: false);
        return item;
    }

    public IReadOnlyList<CardItem> GetPendingPlacementItems()
        => _board?.Items.Where(i => i.PendingPlacement == true).ToList() ?? new List<CardItem>();

    public void PlacePendingItem(string id, Point boardPoint)
    {
        if (_board == null) return;
        var item = _board.Items.FirstOrDefault(i => i.Id == id && i.PendingPlacement == true);
        if (item == null) return;

        item.PendingPlacement = null;
        item.X = boardPoint.X - item.W / 2;
        item.Y = boardPoint.Y - item.H / 2;
        item.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        // Прямой перенос из «неразмещённых» в папку: если отпустили над папкой —
        // кладём внутрь сразу, без промежуточного появления карточки на доске.
        var folder = FindFolderAt(boardPoint, item.Id);
        if (folder != null)
        {
            StoreItemInFolder(item, folder.Id);
            PendingItemsChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        AddCard(item);
        _selected.Clear();
        _selected.Add(item.Id);
        UpdateSelectionVisual();
        NotifySelectionChanged();
        UpdateLinks();
        MarkChanged();
        PendingItemsChanged?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? PendingItemsChanged;

    public void RefreshCollapsedFrames()
    {
        UpdateCollapsedFrameVisibility();
        MarkChanged();
    }

    public CardItem? SelectedItem =>
        _selected.Count > 0 ? _board?.Items.FirstOrDefault(i => i.Id == _selected.First()) : null;

    public IReadOnlyCollection<string> SelectedIds => _selected;

    public void MarkChanged()
    {
        PushHistory();
        BoardChanged?.Invoke(this, EventArgs.Empty);
    }

    private string Snapshot() =>
        _board is null ? "null" : JsonSerializer.Serialize(_board);

    private void PushHistory()
    {
        if (_restoring || _board is null) return;

        var current = Snapshot();
        if (_lastSnapshot is not null && _lastSnapshot != current)
        {
            _undoHistory.Add(_lastSnapshot);
            if (_undoHistory.Count > 100) _undoHistory.RemoveAt(0);
            _redoHistory.Clear();
        }

        _lastSnapshot = current;
        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Undo()
    {
        if (_board is null || _undoHistory.Count == 0) return;

        var previous = _undoHistory[^1];
        _undoHistory.RemoveAt(_undoHistory.Count - 1);
        _redoHistory.Add(Snapshot());
        RestoreSnapshot(previous);
    }

    public void Redo()
    {
        if (_board is null || _redoHistory.Count == 0) return;

        var next = _redoHistory[^1];
        _redoHistory.RemoveAt(_redoHistory.Count - 1);
        _undoHistory.Add(Snapshot());
        RestoreSnapshot(next);
    }

    private void RestoreSnapshot(string json)
    {
        if (_board is null) return;

        try
        {
            var restored = JsonSerializer.Deserialize<Board>(json);
            if (restored is null) return;

            _restoring = true;
            restored.Normalize();

            _board.Name = restored.Name;
            _board.Width = restored.Width;
            _board.Height = restored.Height;
            _board.Items = restored.Items;
            _board.Links = restored.Links;
            _board.Statuses = restored.Statuses;

            var ids = _board.Items.Select(i => i.Id).ToHashSet();
            _selected.RemoveWhere(id => !ids.Contains(id));

            RebuildCards();
            UpdateLinks();
            UpdateSelectionVisual();
            NotifySelectionChanged();
            _lastSnapshot = Snapshot();
            // RebuildCards reapplies search/filter visuals; notify counts may have changed.
            SearchChanged?.Invoke(this, EventArgs.Empty);
            FiltersChanged?.Invoke(this, EventArgs.Empty);
        }
        finally
        {
            _restoring = false;
        }

        HistoryChanged?.Invoke(this, EventArgs.Empty);
        BoardChanged?.Invoke(this, EventArgs.Empty);
    }


    private void UpdateCollapsedFrameVisibility()
    {
        // Для папок содержимое не лежит на холсте (FolderId), геометрическое скрытие не используется.
        foreach (var vm in _vms)
            vm.IsHiddenByCollapsedFrame = false;
    }

    public void OnItemGeometryChanged() { UpdateLinks(); }

    public bool TryStoreInFolderAt(Point boardPoint, CardItem item)
    {
        var folder = FindFolderAt(boardPoint, item.Id);
        if (folder == null) return false;
        StoreItemInFolder(item, folder.Id);
        return true;
    }

    private void StoreItemInFolder(CardItem item, string folderId)
    {
        if (_board == null) return;
        item.FolderId = folderId;
        item.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        _selected.Remove(item.Id);
        if (_controlsById.TryGetValue(item.Id, out var ctl))
        {
            _controlsById.Remove(item.Id);
            if (_cardsLayer.Children.Contains(ctl)) _cardsLayer.Children.Remove(ctl);
            if (_framesLayer.Children.Contains(ctl)) _framesLayer.Children.Remove(ctl);
        }
        _vms.RemoveAll(v => v.Id == item.Id);
        RefreshFolderPreviews();
        if (_openFolderWindows.TryGetValue(folderId, out var win)) { try { win.RefreshContents(); } catch { } }
        UpdateLinks();
        NotifySelectionChanged();
        MarkChanged();
    }

    private async Task AnimateDropIntoFolderAsync(CardItemVm vm, CardItem folder, Point dropPoint)
    {
        try
        {
            if (!_controlsById.TryGetValue(vm.Id, out var ctl))
            {
                StoreItemInFolder(vm.Model, folder.Id);
                return;
            }

            var startX = vm.Model.X;
            var startY = vm.Model.Y;
            var startW = Math.Max(40, vm.Model.W);
            var startH = Math.Max(30, vm.Model.H);
            var targetX = folder.X + folder.W / 2 - startW * 0.12;
            var targetY = folder.Y + Math.Min(folder.Collapsed == true ? 30 : folder.H, 60) * 0.5 - startH * 0.12;

            ctl.RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var durationMs = 240.0;
            while (true)
            {
                var p = Math.Min(1.0, sw.Elapsed.TotalMilliseconds / durationMs);
                // ease-in (falling) with slight settle
                var ease = p * p;
                var x = startX + (targetX - startX) * ease;
                var y = startY + (targetY - startY) * ease + 14 * ease;
                var scale = 1 - 0.86 * ease;
                Canvas.SetLeft(ctl, x);
                Canvas.SetTop(ctl, y);
                ctl.RenderTransform = new ScaleTransform(scale, scale);
                ctl.Opacity = 1 - 0.9 * ease;
                if (p >= 1.0) break;
                await Task.Delay(8);
            }
        }
        catch { }
        finally
        {
            try
            {
                if (_controlsById.TryGetValue(vm.Id, out var ctl))
                {
                    ctl.RenderTransform = null;
                    ctl.Opacity = 1;
                }
            }
            catch { }
            StoreItemInFolder(vm.Model, folder.Id);
        }
    }

    public CardItem? TakeFromFolder(string folderId, string itemId, Point boardPoint)
    {
        if (_board == null) return null;
        var item = _board.Items.FirstOrDefault(i => i.Id == itemId && i.FolderId == folderId);
        if (item == null) return null;
        item.FolderId = null;
        item.X = boardPoint.X - item.W / 2;
        item.Y = boardPoint.Y - item.H / 2;
        item.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        AddCard(item);
        _selected.Clear();
        _selected.Add(item.Id);
        RefreshFolderPreviews();
        UpdateSelectionVisual();
        NotifySelectionChanged();
        UpdateLinks();
        MarkChanged();
        return item;
    }

    public void MoveToInbox(CardItem item)
    {
        if (_board == null) return;
        item.Hidden = null;
        item.Locked = item.Locked; // keep lock state? probably not relevant in inbox
        item.PendingPlacement = true;
        item.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        _selected.Remove(item.Id);

        if (_controlsById.TryGetValue(item.Id, out var ctl))
        {
            _controlsById.Remove(item.Id);
            if (_cardsLayer.Children.Contains(ctl)) _cardsLayer.Children.Remove(ctl);
            if (_framesLayer.Children.Contains(ctl)) _framesLayer.Children.Remove(ctl);
        }
        _vms.RemoveAll(v => v.Id == item.Id);

        UpdateLinks();
        NotifySelectionChanged();
        PendingItemsChanged?.Invoke(this, EventArgs.Empty);
        MarkChanged();
    }

    public void ReorderFolderItem(string folderId, string itemId, int targetVisualIndex)
    {
        if (_board == null) return;
        var folderItems = _board.Items.Where(i => i.FolderId == folderId).ToList();
        var item = folderItems.FirstOrDefault(i => i.Id == itemId);
        if (item == null) return;

        var from = _board.Items.IndexOf(item);
        if (from < 0) return;
        folderItems.Remove(item);
        targetVisualIndex = Math.Clamp(targetVisualIndex, 0, folderItems.Count);

        int insertAt;
        if (targetVisualIndex >= folderItems.Count)
        {
            var last = folderItems.LastOrDefault();
            insertAt = last != null ? _board.Items.IndexOf(last) + 1 : from;
        }
        else
        {
            insertAt = _board.Items.IndexOf(folderItems[targetVisualIndex]);
        }
        if (insertAt < 0) insertAt = from;
        if (insertAt > from) insertAt--;

        _board.Items.RemoveAt(from);
        insertAt = Math.Clamp(insertAt, 0, _board.Items.Count);
        _board.Items.Insert(insertAt, item);
        RefreshFolderPreviews();
        MarkChanged();
    }

    public CardItem? CreateCardInFolder(string folderId, string type)
    {
        if (_board == null) return null;
        var (w, h) = type switch
        {
            "note" => (240.0, 160.0),
            "paragraph" => (320.0, 200.0),
            "link" => (220.0, 100.0),
            "image" => (220.0, 180.0),
            "tome" or "checklist" => (260.0, 150.0),
            _ => (240.0, 160.0),
        };

        CardItem? created = null;

        if (type == "tome" || type == "checklist")
        {
            if (_appVm == null) return null;
            var id = "t" + Guid.NewGuid().ToString("N")[..8];
            var title = type == "checklist" ? Loc.T("checklist_new_title") : Loc.T("tome_default_title");
            var tomeType = type == "checklist" ? "checklist" : "markdown";
            var filePath = _appVm.TomeService.Create(id, title, "", tomeType);
            created = new CardItem
            {
                Id = id,
                Type = "tome",
                X = 0,
                Y = 0,
                W = w,
                H = type == "checklist" ? 170 : 150,
                Title = title,
                Preview = type == "checklist" ? Loc.T("empty_checklist_preview") : Loc.T("empty_tome_preview"),
                FilePath = filePath,
                TomeType = tomeType,
                FolderId = folderId,
                CreatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                AutoSize = false,
                Labels = new(),
            };
        }
        else
        {
            created = new CardItem
            {
                Id = "i" + Guid.NewGuid().ToString("N")[..8],
                Type = type == "image" ? "image" : type,
                X = 0,
                Y = 0,
                W = w,
                H = h,
                Title = type switch
                {
                    "note" => Loc.T("new_note_title"),
                    "paragraph" => Loc.T("new_paragraph_title"),
                    "link" => Loc.T("new_link_title"),
                    "image" => Loc.T("type_image"),
                    _ => Loc.T("type_card"),
                },
                Content = type == "note" ? Loc.T("note_default_content") : null,
                Status = type == "note" ? "todo" : null,
                Url = type == "link" ? "https://example.com" : null,
                FolderId = folderId,
                CreatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                AutoSize = false,
                Labels = new(),
            };
        }

        _board.Items.Add(created);
        RefreshFolderPreviews();
        if (_openFolderWindows.TryGetValue(folderId, out var fw)) fw.RefreshContents();
        MarkChanged();
        _ = OpenEditorForItemAsync(created);
        return created;
    }

    private async Task OpenEditorForItemAsync(CardItem item)
    {
        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner == null || _board == null) return;
        try
        {
            if (item.Type == "note")
            {
                var win = new NoteWindow(item, _board.Statuses);
                win.Saved += (_, __) => { item.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); RefreshFolderPreviews(); MarkChanged(); };
                win.Closed += (_, __) => { item.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); RefreshFolderPreviews(); MarkChanged(); foreach (var fw in _openFolderWindows.Values) fw.RefreshContents(); };
                win.Show(owner);
                return;
            }
            if (item.Type == "tome")
            {
                if (_appVm == null) return;
                if (string.IsNullOrWhiteSpace(item.FilePath))
                {
                    item.FilePath = _appVm.TomeService.Create(item.Id, item.Title ?? Loc.T("tome_default_title"), item.Content ?? "", item.TomeType ?? "markdown");
                }
                var win = new TomeWindow(_appVm, item.FilePath!);
                win.Saved += (_, e) =>
                {
                    item.Title = e.Title;
                    item.TomeType = string.IsNullOrWhiteSpace(e.TomeType) ? (item.TomeType ?? "markdown") : e.TomeType;
                    item.Preview = BuildTomePreview(e.Content, item.TomeType);
                    item.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    RefreshFolderPreviews();
                    MarkChanged();
                    foreach (var fw in _openFolderWindows.Values) fw.RefreshContents();
                };
                await win.ShowDialog(owner);
                return;
            }
            if (item.Type is "paragraph" or "link")
            {
                var dlg = new CardEditDialog(item, _board.Statuses, PickImageForDialogAsync);
                var ok = await dlg.ShowDialog<bool?>(owner);
                if (ok == true)
                {
                    item.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    RefreshFolderPreviews();
                    MarkChanged();
                    foreach (var fw in _openFolderWindows.Values) fw.RefreshContents();
                }
            }
            // image: no inline editor window in this flow; can be picked later
        }
        catch { }
    }

    private void ApplyTransform()
    {
        var m = Matrix.CreateScale(_zoom, _zoom) * Matrix.CreateTranslation(_offset.X, _offset.Y);
        _boardSurface.RenderTransform = new MatrixTransform(m);
        ZoomChanged?.Invoke(this, _zoom);
    }

    private Point ScreenToBoard(Point screen)
        => new((screen.X - _offset.X) / _zoom, (screen.Y - _offset.Y) / _zoom);

    internal Point ScreenToBoardPoint(Point screen) => ScreenToBoard(screen);

    private void ZoomAt(Point screen, double factor)
    {
        var before = ScreenToBoard(screen);
        _zoom = Math.Max(0.15, Math.Min(4, _zoom * factor));
        _offset = new Point(screen.X - before.X * _zoom, screen.Y - before.Y * _zoom);
        ApplyTransform();
    }

    public void ZoomIn() => ZoomAt(new Point(Bounds.Width / 2, Bounds.Height / 2), 1.15);
    public void ZoomOut() => ZoomAt(new Point(Bounds.Width / 2, Bounds.Height / 2), 1 / 1.15);

    public void ZoomReset()
    {
        _zoom = 1.0;
        _offset = new Point(0, 0);
        ApplyTransform();
    }

    private void OnPointerWheel(object? sender, PointerWheelEventArgs e)
    {
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            e.Handled = true;
            ZoomAt(e.GetPosition(this), e.Delta.Y > 0 ? 1.12 : 1 / 1.12);
            return;
        }

        e.Handled = true;
        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            _offset = new Point(_offset.X + e.Delta.Y * 60, _offset.Y);
        else
            _offset = new Point(_offset.X, _offset.Y + e.Delta.Y * 60);
        ApplyTransform();
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        Focus();
        var props = e.GetCurrentPoint(this).Properties;

        if (props.IsMiddleButtonPressed)
        {
            _isPanning = true;
            _panStart = e.GetPosition(this);
            _panStartOffset = _offset;
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }

        if (props.IsRightButtonPressed)
        {
            if (_tool != BoardTool.Select)
            {
                SetTool(BoardTool.Select);
                e.Handled = true;
                return;
            }

            _lastContextBoardPoint = ScreenToBoard(e.GetPosition(this));
            return;
        }

        if (!props.IsLeftButtonPressed) return;

        var src = e.Source as Control;
        var onCard = src?.FindAncestorOfType<CardControl>() != null;
        var onFrame = src?.FindAncestorOfType<FrameControl>() != null;
        if (onCard || onFrame) return;

        var boardPoint = ScreenToBoard(e.GetPosition(this));

        if (_tool == BoardTool.Pan)
        {
            _isPanning = true;
            _panStart = e.GetPosition(this);
            _panStartOffset = _offset;
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }

        if (_tool == BoardTool.Zoom)
        {
            ZoomAt(e.GetPosition(this), 1.25);
            e.Handled = true;
            return;
        }

        if (_tool is BoardTool.Note or BoardTool.Paragraph or BoardTool.Tome or BoardTool.Checklist
                  or BoardTool.Link or BoardTool.Frame or BoardTool.Image)
        {
            var tool = _tool;
            SetTool(BoardTool.Select);

            switch (tool)
            {
                case BoardTool.Note: CreateCard("note", boardPoint); break;
                case BoardTool.Paragraph: CreateCard("paragraph", boardPoint); break;
                case BoardTool.Link: CreateCard("link", boardPoint); break;
                case BoardTool.Frame: CreateCard("folder", boardPoint); break;
                case BoardTool.Tome: _ = CreateTomeAsync(boardPoint); break;
                case BoardTool.Checklist: _ = CreateChecklistAsync(boardPoint); break;
                case BoardTool.Image: _ = AddImageAsync(boardPoint); break;
            }

            e.Handled = true;
            return;
        }

        _isMarquee = true;
        _marqueeStart = e.GetPosition(this);
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            _selected.Clear();
            UpdateSelectionVisual();
            NotifySelectionChanged();
        }

        _marqueeRect.Margin = new Thickness(_marqueeStart.X, _marqueeStart.Y, 0, 0);
        _marqueeRect.Width = 0;
        _marqueeRect.Height = 0;
        _marqueeRect.IsVisible = true;

        e.Pointer.Capture(this);
        e.Handled = true;
    }

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        var pos = e.GetPosition(this);

        if (_isPanning)
        {
            _offset = _panStartOffset + (pos - _panStart);
            ApplyTransform();
            return;
        }

        if (_isMarquee)
        {
            var x = Math.Min(pos.X, _marqueeStart.X);
            var y = Math.Min(pos.Y, _marqueeStart.Y);
            var w = Math.Abs(pos.X - _marqueeStart.X);
            var h = Math.Abs(pos.Y - _marqueeStart.Y);

            _marqueeRect.Margin = new Thickness(x, y, 0, 0);
            _marqueeRect.Width = w;
            _marqueeRect.Height = h;
        }
    }

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_isPanning)
        {
            _isPanning = false;
            e.Pointer.Capture(null);
            return;
        }

        if (_isMarquee)
        {
            _isMarquee = false;
            e.Pointer.Capture(null);

            var rect = new Rect(
                _marqueeRect.Margin.Left,
                _marqueeRect.Margin.Top,
                _marqueeRect.Width,
                _marqueeRect.Height);

            if (rect.Width > 4 || rect.Height > 4)
            {
                var b1 = ScreenToBoard(rect.TopLeft);
                var b2 = ScreenToBoard(rect.BottomRight);
                var bRect = new Rect(b1, b2).Normalize();

                foreach (var vm in _vms)
                {
                    var itemRect = new Rect(vm.Model.X, vm.Model.Y, vm.Model.W, vm.Model.H);
                    if (bRect.Intersects(itemRect))
                        _selected.Add(vm.Id);
                }
            }

            _marqueeRect.IsVisible = false;
            UpdateSelectionVisual();
            NotifySelectionChanged();
        }
    }

    private void OnPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        _isPanning = false;
        if (_isMarquee)
        {
            _isMarquee = false;
            _marqueeRect.IsVisible = false;
        }
    }

    private void RebuildCards()
    {
        _framesLayer.Children.Clear();
        _cardsLayer.Children.Clear();
        _vms.Clear();
        _controlsById.Clear();

        if (_board == null) return;

        var folders = _board.Items.Where(i => (i.Type == "frame" || i.Type == "folder") && i.PendingPlacement != true).ToList();
        var cards = _board.Items.Where(i => i.Type != "frame" && i.Type != "folder" && i.PendingPlacement != true && string.IsNullOrWhiteSpace(i.FolderId)).ToList();

        foreach (var item in folders) AddFrame(item);
        foreach (var item in cards) AddCard(item);

        RefreshFolderPreviews();
        UpdateSelectionVisual();
        ApplySearchClasses();
        if (IsFilterActive) ApplyFilters();
    }

    public void RefreshFolderPreviews()
    {
        if (_board == null) return;
        foreach (var vm in _vms.Where(v => v.IsFolder))
        {
            var inside = _board.Items.Where(i => i.FolderId == vm.Id).ToList();
            var lines = inside.Take(5).Select(i =>
            {
                var t = string.IsNullOrWhiteSpace(i.Title) ? Loc.TypeName(i.Type) : i.Title!;
                if (t.Length > 28) t = t[..28] + "…";
                return new FolderPreviewEntry(t, i.Type, i.TomeType, i.Status);
            }).ToList();
            vm.SetFolderPreview(lines, inside.Count);

            // авто-высота по количеству карточек (до 5 строк превью)
            if (vm.Model.Collapsed != true)
            {
                var shown = Math.Min(inside.Count, 5);
                var desired = 26 + 18 + (shown == 0 ? 28 : shown * 24);
                desired = Math.Max(desired, 90);
                if (Math.Abs(vm.Model.H - desired) > 0.5)
                {
                    vm.Model.H = desired;
                    vm.SyncSize();
                    if (_controlsById.TryGetValue(vm.Id, out var ctl))
                        ctl.Height = vm.Model.H;
                }
            }

            if (_controlsById.TryGetValue(vm.Id, out var ctl2) && ctl2 is FrameControl fc) fc.ApplyState();
        }
    }

    private void CloseFolderWindowIfOpen(string folderId)
    {
        if (_openFolderWindows.TryGetValue(folderId, out var win))
        {
            _openFolderWindows.Remove(folderId);
            try { win.Close(); } catch { }
        }
    }

    private void CloseAllFolderWindows()
    {
        foreach (var win in _openFolderWindows.Values.ToList())
        {
            try { win.Close(); } catch { }
        }
        _openFolderWindows.Clear();
    }

    private void RefreshOpenFolderWindows()
    {
        foreach (var win in _openFolderWindows.Values.ToList())
        {
            try { win.RefreshContents(); } catch { }
        }
    }

    public void OpenFolderWindow(CardItem folder)
    {
        if (_board == null) return;
        if (_openFolderWindows.TryGetValue(folder.Id, out var existing))
        {
            try { existing.Activate(); return; } catch { _openFolderWindows.Remove(folder.Id); }
        }
        var owner = TopLevel.GetTopLevel(this) as Window;
        var win = new FolderWindow(folder, _board, this);
        _openFolderWindows[folder.Id] = win;
        win.Closed += (_, _) =>
        {
            _openFolderWindows.Remove(folder.Id);
            RefreshFolderPreviews();
        };
        if (owner != null) win.Show(owner); else win.Show();
    }

    private bool TryStoreInOpenFolderWindowAtScreen(PixelPoint screenPoint, CardItem item)
    {
        foreach (var (fid, win) in _openFolderWindows.ToList())
        {
            try
            {
                var pos = win.Position;
                var rect = new PixelRect(pos.X, pos.Y, (int)Math.Max(1, win.Width), (int)Math.Max(1, win.Height));
                if (rect.Contains(screenPoint))
                {
                    item.FolderId = fid;
                    item.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    _selected.Remove(item.Id);
                    if (_controlsById.TryGetValue(item.Id, out var ctl))
                    {
                        _controlsById.Remove(item.Id);
                        _cardsLayer.Children.Remove(ctl);
                    }
                    _vms.RemoveAll(v => v.Id == item.Id);
                    RefreshFolderPreviews();
                    RefreshOpenFolderWindows();
                    UpdateLinks();
                    NotifySelectionChanged();
                    MarkChanged();
                    return true;
                }
            }
            catch { }
        }
        return false;
    }

    public bool TryMoveFolderItemToOpenFolderWindow(string sourceFolderId, string itemId, PixelPoint screenPoint)
    {
        if (_board == null) return false;
        var item = _board.Items.FirstOrDefault(i => i.Id == itemId && i.FolderId == sourceFolderId);
        if (item == null) return false;

        foreach (var (fid, win) in _openFolderWindows.ToList())
        {
            if (fid == sourceFolderId) continue;
            try
            {
                var pos = win.Position;
                var rect = new PixelRect(pos.X, pos.Y, (int)Math.Max(1, win.Width), (int)Math.Max(1, win.Height));
                if (rect.Contains(screenPoint))
                {
                    item.FolderId = fid;
                    item.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    RefreshFolderPreviews();
                    RefreshOpenFolderWindows();
                    MarkChanged();
                    return true;
                }
            }
            catch { }
        }
        return false;
    }

    private bool IsScreenOverOpenFolderWindow(PixelPoint screenPoint)
    {
        foreach (var (_, win) in _openFolderWindows.ToList())
        {
            try
            {
                var pos = win.Position;
                var rect = new PixelRect(pos.X, pos.Y, (int)Math.Max(1, win.Width), (int)Math.Max(1, win.Height));
                if (rect.Contains(screenPoint)) return true;
            }
            catch { }
        }
        return false;
    }

    private CardItem? FindFolderAt(Point boardPoint, string? excludeId = null)
    {
        if (_board == null) return null;
        return _board.Items
            .Where(i => (i.Type == "folder" || i.Type == "frame") && i.Id != excludeId)
            .Where(f =>
            {
                var fh = f.Collapsed == true ? 30 : (f.H > 30 ? f.H : 180);
                // включаем область язычка/заголовка (может выступать) и всё тело папки
                return boardPoint.X >= f.X - 4 && boardPoint.X <= f.X + f.W + 4 &&
                       boardPoint.Y >= f.Y - 4 && boardPoint.Y <= f.Y + fh + 4;
            })
            .OrderBy(f => Math.Max(1, f.W) * Math.Max(1, f.H))
            .FirstOrDefault(); // при вложенности — самая маленькая (внутренняя) папка
    }

    private void SetDropTargetFolder(string? folderId)
    {
        if (_dropTargetFolderId == folderId) return;
        if (_dropTargetFolderId != null && _controlsById.TryGetValue(_dropTargetFolderId, out var oldCtl) && oldCtl is FrameControl oldFc)
            oldFc.SetDropTarget(false);
        _dropTargetFolderId = folderId;
        if (_dropTargetFolderId != null && _controlsById.TryGetValue(_dropTargetFolderId, out var newCtl) && newCtl is FrameControl newFc)
            newFc.SetDropTarget(true);
    }

    private CardItemVm CreateVm(CardItem item) =>
        new(item, _board?.Statuses, _appVm?.ImageService);

    private void AddFrame(CardItem model)
    {
        var vm = CreateVm(model);
        vm.SyncSize();
        _vms.Add(vm);

        var control = new FrameControl { DataContext = vm };
        Canvas.SetLeft(control, model.X);
        Canvas.SetTop(control, model.Y);
        AttachFrameDrag(control, vm);
        AttachFrameContextMenu(control, vm);
        _framesLayer.Children.Add(control);
        _controlsById[model.Id] = control;
    }

    private void AddCard(CardItem model)
    {
        var vm = CreateVm(model);
        vm.SyncSize();
        _vms.Add(vm);

        var control = new CardControl { DataContext = vm };
        Canvas.SetLeft(control, model.X);
        Canvas.SetTop(control, model.Y);
        AttachCardDrag(control, vm);
        AttachCardContextMenu(control, vm);
        _cardsLayer.Children.Add(control);
        _controlsById[model.Id] = control;
    }

    private void SetCardsPerfMode(bool perf, System.Collections.Generic.IEnumerable<string>? ids = null)
    {
        if (ids == null)
        {
            foreach (var ctl in _controlsById.Values)
                if (ctl is CardControl c) c.SetPerfMode(perf);
            return;
        }
        foreach (var id in ids)
            if (_controlsById.TryGetValue(id, out var ctl) && ctl is CardControl c) c.SetPerfMode(perf);
    }

    private void AttachCardDrag(Control control, CardItemVm cardVm)
    {
        control.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(control).Properties.IsLeftButtonPressed) return;

            var src = e.Source as Control;
            if (IsResizeHandle(src)) return;
            if (src?.FindAncestorOfType<Button>() != null) return;

            if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
            {
                HandleCtrlLinkClick(cardVm);
                e.Handled = true;
                return;
            }

            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            {
                if (!_selected.Add(cardVm.Id)) _selected.Remove(cardVm.Id);
            }
            else
            {
                if (!_selected.Contains(cardVm.Id))
                {
                    _selected.Clear();
                    _selected.Add(cardVm.Id);
                }
                // Обычный клик переназначает якорь связей (как в Electron)
                _linkAnchorId = cardVm.Id;
            }

            UpdateSelectionVisual();
            NotifySelectionChanged();

            var startScreen = e.GetPosition(this);
            var moving = _selected
                .Select(id => _vms.FirstOrDefault(v => v.Id == id))
                .Where(v => v != null && v.Model.Type != "frame" && v.Model.Type != "folder" && v.Model.Locked != true)
                .Select(v => (Vm: v!, StartX: v!.Model.X, StartY: v!.Model.Y))
                .ToList();
            if (moving.Count == 0) { try { e.Pointer.Capture(null); } catch { } return; }

            var moved = false;
            var perfOn = false;
            DragGhostWindow? ghostWin = null;
            var ownerWin = TopLevel.GetTopLevel(this) as Window;
            e.Pointer.Capture(control);

            EventHandler<PointerEventArgs>? onMove = null;
            EventHandler<PointerReleasedEventArgs>? onUp = null;
            EventHandler<PointerCaptureLostEventArgs>? onLost = null;
            void cleanup(bool commit, PixelPoint? screenPt = null)
            {
                if (onMove != null) control.RemoveHandler(PointerMovedEvent, onMove);
                if (onUp != null) control.RemoveHandler(PointerReleasedEvent, onUp);
                if (onLost != null) control.RemoveHandler(PointerCaptureLostEvent, onLost);
                try { e.Pointer.Capture(null); } catch { }
                if (perfOn) SetCardsPerfMode(false);
                if (ghostWin != null) { try { ghostWin.Close(); } catch { } ghostWin = null; }
                SetDropTargetFolder(null);
                foreach (var (vm, _, _) in moving)
                    if (_controlsById.TryGetValue(vm.Id, out var ctl2)) ctl2.Opacity = 1;
                if (commit && moved)
                {
                    var movedVm = _vms.FirstOrDefault(v => v.Id == cardVm.Id);
                    if (movedVm != null)
                    {
                        if (screenPt.HasValue && TryStoreInOpenFolderWindowAtScreen(screenPt.Value, movedVm.Model))
                            return;
                        var dropPt = new Point(movedVm.Model.X + movedVm.Model.W / 2, movedVm.Model.Y + movedVm.Model.H / 2);
                        Point? cursorBoard = null;
                        if (screenPt.HasValue)
                        {
                            try { cursorBoard = ScreenToBoard(this.PointToClient(screenPt.Value)); } catch { }
                        }
                        var folder = (cursorBoard.HasValue ? FindFolderAt(cursorBoard.Value, movedVm.Model.Id) : null)
                                     ?? FindFolderAt(dropPt, movedVm.Model.Id);
                        if (folder != null)
                        {
                            _ = AnimateDropIntoFolderAsync(movedVm, folder, cursorBoard ?? dropPt);
                            return;
                        }
                    }
                    MarkChanged();
                }
            }

            onMove = (_, ev) =>
            {
                if (!ev.GetCurrentPoint(control).Properties.IsLeftButtonPressed && !ev.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                {
                    cleanup(moved);
                    return;
                }
                var cur = ev.GetPosition(this);
                var dx = (cur.X - startScreen.X) / _zoom;
                var dy = (cur.Y - startScreen.Y) / _zoom;
                if (!moved && (Math.Abs(dx) > 2 || Math.Abs(dy) > 2)) { moved = true; if (!perfOn) { perfOn = true; SetCardsPerfMode(true); } }
                if (!moved) return;

                foreach (var (vm, startX, startY) in moving)
                {
                    var nx = startX + dx;
                    var ny = startY + dy;
                    if (moving.Count == 1)
                    {
                        var snapped = ApplySnap(new Point(nx, ny), vm.Model);
                        nx = snapped.X;
                        ny = snapped.Y;
                    }
                    vm.Model.X = nx;
                    vm.Model.Y = ny;
                    if (_controlsById.TryGetValue(vm.Id, out var ctl))
                    {
                        Canvas.SetLeft(ctl, vm.Model.X);
                        Canvas.SetTop(ctl, vm.Model.Y);
                    }
                }

                try
                {
                    var sp = this.PointToScreen(ev.GetPosition(this));
                    var overWin = IsScreenOverOpenFolderWindow(sp);
                    if (overWin)
                    {
                        SetDropTargetFolder(null);
                        if (ghostWin == null && ownerWin != null)
                        {
                            try { ghostWin = new DragGhostWindow(cardVm.Title); ghostWin.Show(ownerWin); } catch { ghostWin = null; }
                        }
                        ghostWin?.MoveToScreen(sp);
                        foreach (var (vm, _, _) in moving)
                            if (_controlsById.TryGetValue(vm.Id, out var ctl)) ctl.Opacity = 0;
                    }
                    else
                    {
                        if (ghostWin != null) { try { ghostWin.Close(); } catch { } ghostWin = null; }
                        foreach (var (vm, _, _) in moving)
                            if (_controlsById.TryGetValue(vm.Id, out var ctl)) ctl.Opacity = 1;
                        var boardPt = ScreenToBoard(ev.GetPosition(this));
                        var movedVm = moving[0].Vm;
                        var dropPt = new Point(movedVm.Model.X + movedVm.Model.W / 2, movedVm.Model.Y + movedVm.Model.H / 2);
                        var folder = FindFolderAt(boardPt, movedVm.Id) ?? FindFolderAt(dropPt, movedVm.Id);
                        SetDropTargetFolder(folder?.Id);
                    }
                }
                catch { }

                UpdateLinks();
                ev.Handled = true;
            };
            onUp = (_, ev) =>
            {
                PixelPoint? sp = null;
                try { sp = this.PointToScreen(ev.GetPosition(this)); } catch { }
                cleanup(true, sp);
                ev.Handled = true;
            };
            onLost = (_, _) => cleanup(moved);

            control.AddHandler(PointerMovedEvent, onMove, RoutingStrategies.Tunnel);
            control.AddHandler(PointerReleasedEvent, onUp, RoutingStrategies.Tunnel);
            control.AddHandler(PointerCaptureLostEvent, onLost, RoutingStrategies.Tunnel);
            e.Handled = true;
        };
    }

    /// <summary>
    /// Поднимает папку наверх по Z-порядку. Раньше здесь элемент удаляли и
    /// добавляли заново прямо внутри PointerPressed — из-за этого событие
    /// не доходило до RouteFinished, и Avalonia не успевала распознать
    /// Tapped/DoubleTapped. Двойной клик по папке переставал работать.
    /// </summary>
    private void BringFrameToFront(Control control)
    {
        control.ZIndex = ++_topZIndex;
    }

    private void AttachFrameDrag(Control control, CardItemVm frameVm)
    {
        control.AddHandler(InputElement.PointerPressedEvent, (_, e) =>
        {
            if (!e.GetCurrentPoint(control).Properties.IsLeftButtonPressed) return;
            var src = e.Source as Control;
            if (src?.FindAncestorOfType<Button>() != null) return;
            if (src?.Name == "FrameResize") return;

            BringFrameToFront(control);

            _selected.Clear();
            _selected.Add(frameVm.Id);
            UpdateSelectionVisual();
            NotifySelectionChanged();
        }, RoutingStrategies.Tunnel);

        var header = control.FindControl<Border>("FrameHeader");
        if (header == null) return;

        header.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(header).Properties.IsLeftButtonPressed) return;
            var src = e.Source as Control;
            if (src?.FindAncestorOfType<Button>() != null) return;

            BringFrameToFront(control);

            _selected.Clear();
            _selected.Add(frameVm.Id);
            UpdateSelectionVisual();
            NotifySelectionChanged();

            var startScreen = e.GetPosition(this);
            var startX = frameVm.Model.X;
            var startY = frameVm.Model.Y;
            var inside = new List<(CardItem Item, double StartX, double StartY)>();
            var moved = false;
            var captured = false;

            EventHandler<PointerEventArgs>? onMove = null;
            EventHandler<PointerReleasedEventArgs>? onUp = null;
            EventHandler<PointerCaptureLostEventArgs>? onLost = null;
            void cleanup(bool commit)
            {
                if (onMove != null) header.RemoveHandler(PointerMovedEvent, onMove);
                if (onUp != null) header.RemoveHandler(PointerReleasedEvent, onUp);
                if (onLost != null) header.RemoveHandler(PointerCaptureLostEvent, onLost);
                if (captured) { try { e.Pointer.Capture(null); } catch { } }
                if (moved) UpdateCollapsedFrameVisibility();
                if (commit && moved) MarkChanged();
            }

            onMove = (_, ev) =>
            {
                if (!ev.GetCurrentPoint(header).Properties.IsLeftButtonPressed && !ev.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                {
                    cleanup(moved);
                    return;
                }
                var cur = ev.GetPosition(this);
                var dx = (cur.X - startScreen.X) / _zoom;
                var dy = (cur.Y - startScreen.Y) / _zoom;
                if (!moved)
                {
                    if (Math.Abs(dx) < 3 && Math.Abs(dy) < 3) return;
                    moved = true;
                    try { e.Pointer.Capture(header); captured = true; } catch { }
                }

                frameVm.Model.X = startX + dx;
                frameVm.Model.Y = startY + dy;
                if (_controlsById.TryGetValue(frameVm.Id, out var frameCtl))
                {
                    Canvas.SetLeft(frameCtl, frameVm.Model.X);
                    Canvas.SetTop(frameCtl, frameVm.Model.Y);
                }

                foreach (var (item, ix, iy) in inside)
                {
                    item.X = ix + dx;
                    item.Y = iy + dy;
                    if (_controlsById.TryGetValue(item.Id, out var ctl))
                    {
                        Canvas.SetLeft(ctl, item.X);
                        Canvas.SetTop(ctl, item.Y);
                    }
                }
                UpdateLinks();
                ev.Handled = true;
            };
            onUp = (_, ev) =>
            {
                cleanup(true);
                if (moved) ev.Handled = true;
            };
            onLost = (_, _) => cleanup(moved);

            header.AddHandler(PointerMovedEvent, onMove, RoutingStrategies.Tunnel);
            header.AddHandler(PointerReleasedEvent, onUp, RoutingStrategies.Tunnel);
            header.AddHandler(PointerCaptureLostEvent, onLost, RoutingStrategies.Tunnel);
            // не захватываем сразу и не помечаем handled — чтобы двойной клик по папке сработал
        };
    }

    private static bool ItemCenterInsideFrame(CardItem item, CardItem frame)
    {
        var cx = item.X + item.W / 2;
        var cy = item.Y + item.H / 2;
        var fh = frame.H > 28 ? frame.H : 120;
        return cx >= frame.X && cx <= frame.X + frame.W
            && cy >= frame.Y && cy <= frame.Y + fh;
    }

    private static bool IsResizeHandle(Control? src)
    {
        var current = src;
        while (current != null)
        {
            if (current.Name == "ResizeHandle" || current.Name == "FrameResize")
                return true;
            current = current.Parent as Control;
        }
        return false;
    }

    private void UpdateSelectionVisual()
    {
        foreach (var (id, control) in _controlsById)
        {
            var selected = _selected.Contains(id);
            if (control is CardControl card) card.SetSelected(selected);
            else if (control is FrameControl frame) frame.SetSelected(selected);
        }
    }

    private void NotifySelectionChanged() => SelectionChanged?.Invoke(this, EventArgs.Empty);

    private void UpdateLinks()
    {
        if (_board == null) return;
        var color = _linkColorPreview ?? GetConfiguredLinkColorHex();
        _linksLayer.Update(_board.Items.ToList(), _board.Links.ToList(), color);
    }

    /// <summary>
    /// Живой предпросмотр цвета связей из окна настроек. null — вернуться
    /// к сохранённому значению из AppSettings.LinkColor.
    /// </summary>
    public void SetLinkColorPreview(string? color)
    {
        _linkColorPreview = string.IsNullOrWhiteSpace(color) ? null : color;
        UpdateLinks();
    }

    private string GetConfiguredLinkColorHex()
    {
        var configured = _appVm?.Settings?.LinkColor;
        if (!string.IsNullOrWhiteSpace(configured))
        {
            try
            {
                _ = Color.Parse(configured);
                return configured;
            }
            catch
            {
                // Некорректное значение в настройках — используем акцент темы.
            }
        }
        return GetAccentHex();
    }

    private void HandleCtrlLinkClick(CardItemVm cardVm)
    {
        if (_board == null) return;
        if (cardVm.Model.Type == "frame") return;

        _board.Links ??= new System.Collections.Generic.List<CardLink>();

        // Нет якоря — назначаем текущую карточку якорем
        if (string.IsNullOrEmpty(_linkAnchorId))
        {
            _linkAnchorId = cardVm.Id;
            _selected.Clear();
            _selected.Add(cardVm.Id);
            UpdateSelectionVisual();
            NotifySelectionChanged();
            if (_appVm != null) _appVm.StatusText = Loc.F("link_anchor_set", ShortTitle(cardVm.Model));
            return;
        }

        // Повторный Ctrl+клик по якорю — отмена режима связывания
        if (_linkAnchorId == cardVm.Id)
        {
            _linkAnchorId = null;
            if (_appVm != null) _appVm.StatusText = Loc.T("link_cancelled");
            return;
        }

        var anchor = _board.Items.FirstOrDefault(i => i.Id == _linkAnchorId);
        if (anchor == null || anchor.Type == "frame")
        {
            // Якорь потерян — делаем текущую карточку новым якорем
            _linkAnchorId = cardVm.Id;
            _selected.Clear();
            _selected.Add(cardVm.Id);
            UpdateSelectionVisual();
            NotifySelectionChanged();
            if (_appVm != null) _appVm.StatusText = Loc.F("link_anchor_new", ShortTitle(cardVm.Model));
            return;
        }

        var existing = _board.Links.FirstOrDefault(l =>
            (l.From == anchor.Id && l.To == cardVm.Id) || (l.From == cardVm.Id && l.To == anchor.Id));
        if (existing != null)
        {
            _board.Links.Remove(existing);
            if (_appVm != null) _appVm.StatusText = Loc.F("link_removed", ShortTitle(anchor), ShortTitle(cardVm.Model));
        }
        else
        {
            _board.Links.Add(new CardLink
            {
                Id = "l" + Guid.NewGuid().ToString("N")[..10],
                From = anchor.Id,
                To = cardVm.Id
            });
            if (_appVm != null) _appVm.StatusText = Loc.F("link_created", ShortTitle(anchor), ShortTitle(cardVm.Model));
        }

        // Якорь НЕ сбрасываем (fan-режим, как в Electron): можно связать якорь с несколькими карточками подряд.
        // Подсвечиваем цель, чтобы было видно, что связь применена к ней.
        _selected.Clear();
        _selected.Add(cardVm.Id);
        UpdateSelectionVisual();
        NotifySelectionChanged();
        UpdateLinks();
        MarkChanged();
    }

    private static string ShortTitle(CardItem item)
    {
        var t = (item.Title ?? "").Trim();
        if (string.IsNullOrEmpty(t))
            t = Loc.TypeName(item.Type);
        return t.Length > 28 ? t[..28] + "…" : t;
    }

    public void ApplyBoardBackground(string? key)
    {
        if (_patternLayer == null) return;
        _patternLayer.Background = ResolveBoardBackgroundBrush(key);
    }

    private static readonly Dictionary<string, IBrush> _svgPatternCache = new(StringComparer.OrdinalIgnoreCase);

    private static IBrush ResolveBoardBackgroundBrush(string? key)
    {
        var k = (key ?? "none").Trim();
        if (string.IsNullOrEmpty(k) || k.Equals("none", StringComparison.OrdinalIgnoreCase))
            return Brushes.Transparent;

        // Совместимость со старыми/промежуточными ключами настроек
        var norm = k.ToLowerInvariant() switch
        {
            "spiders" => "PatternCircles",
            "garden" => "PatternTopography",
            "halloween" => "PatternIntersection",
            "stars" => "PatternDotGrid",
            "clouds" => "PatternClouds",
            "patternabstractweb" => "PatternCircles",
            "patternblueprint" => "PatternBeams",
            "patternflowers" => "PatternTopography",
            "patternmemphis" => "PatternBeams",
            "patterncontour" => "PatternTopography",
            "patternconstellations" when !HasResource("PatternConstellations") => "PatternCircles",
            _ => k
        };

        // Кодовые паттерны (DotGrid/Waves) — из ресурсов
        if (norm.Equals("PatternDotGrid", StringComparison.OrdinalIgnoreCase) ||
            norm.Equals("PatternWaves", StringComparison.OrdinalIgnoreCase))
        {
            if (TryGetBrushResource(norm, out var b)) return b;
        }

        // SVG-файловые паттерны — рендерим в коде (надёжнее, чем XAML+VisualBrush)
        if (TryCreateSvgPatternBrush(norm, out var svgBrush)) return svgBrush;

        if (TryGetBrushResource(norm, out var brush)) return brush;

        if (!norm.StartsWith("Pattern", StringComparison.OrdinalIgnoreCase))
        {
            var normalized = "Pattern" + char.ToUpperInvariant(norm[0]) + norm[1..];
            if (TryCreateSvgPatternBrush(normalized, out svgBrush)) return svgBrush;
            if (TryGetBrushResource(normalized, out brush)) return brush;
        }

        return Brushes.Transparent;
    }

    private static bool TryCreateSvgPatternBrush(string key, out IBrush brush)
    {
        brush = Brushes.Transparent;
        if (!TryGetSvgPatternAsset(key, out var asset, out var baseSize, out var opacity))
            return false;

        var tint = GetThemeTextColor();
        try
        {
            var rendered = RenderSvgPatternTile(asset, baseSize, tint);
            if (rendered == null) return false;
            var (bmp, tw, th) = rendered.Value;

            var cacheKey = $"{key}|{tw}x{th}|{tint.ToUInt32():X8}|{opacity:0.###}";
            if (_svgPatternCache.TryGetValue(cacheKey, out var cached))
            {
                bmp.Dispose();
                brush = cached;
                return true;
            }

            var ib = new ImageBrush(bmp)
            {
                TileMode = TileMode.Tile,
                Stretch = Stretch.Fill,
                AlignmentX = AlignmentX.Left,
                AlignmentY = AlignmentY.Top,
                DestinationRect = new RelativeRect(0, 0, tw, th, RelativeUnit.Absolute),
                Opacity = opacity
            };
            _svgPatternCache[cacheKey] = ib;
            brush = ib;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool TryGetSvgPatternAsset(string key, out string assetUri, out int baseSize, out double opacity)
    {
        assetUri = "";
        baseSize = 120;
        opacity = 0.05;
        var k = key.ToLowerInvariant();
        switch (k)
        {
            case "patternboxes": assetUri = "avares://CheckLore.App/Assets/Patterns/boxes.svg"; baseSize = 120; opacity = 0.05; return true;
            case "patternbubbles": assetUri = "avares://CheckLore.App/Assets/Patterns/bubbles.svg"; baseSize = 120; opacity = 0.05; return true;
            case "patterncircuit": assetUri = "avares://CheckLore.App/Assets/Patterns/circuit-board.svg"; baseSize = 120; opacity = 0.05; return true;
            case "patterncorkscrew": assetUri = "avares://CheckLore.App/Assets/Patterns/cork-screw.svg"; baseSize = 120; opacity = 0.05; return true;
            case "patternclouds": assetUri = "avares://CheckLore.App/Assets/Patterns/endless-clouds.svg"; baseSize = 120; opacity = 0.05; return true;
            case "patterngears": assetUri = "avares://CheckLore.App/Assets/Patterns/floating-cogs.svg"; baseSize = 140; opacity = 0.05; return true;
            case "patternornament": assetUri = "avares://CheckLore.App/Assets/Patterns/formal-invitation.svg"; baseSize = 120; opacity = 0.05; return true;
            case "patternintersection": assetUri = "avares://CheckLore.App/Assets/Patterns/happy-intersection.svg"; baseSize = 120; opacity = 0.05; return true;
            case "patternhexagons": assetUri = "avares://CheckLore.App/Assets/Patterns/hexagons.svg"; baseSize = 112; opacity = 0.055; return true; // сохранение пропорций 28x49
            case "patternjigsaw": assetUri = "avares://CheckLore.App/Assets/Patterns/jigsaw.svg"; baseSize = 120; opacity = 0.05; return true;
            case "patterncircles": assetUri = "avares://CheckLore.App/Assets/Patterns/overlapping-circles.svg"; baseSize = 120; opacity = 0.05; return true;
            case "patternpiano": assetUri = "avares://CheckLore.App/Assets/Patterns/piano-man.svg"; baseSize = 120; opacity = 0.05; return true;
            case "patternbeams": assetUri = "avares://CheckLore.App/Assets/Patterns/steel-beams.svg"; baseSize = 120; opacity = 0.05; return true;
            case "patterntopography": assetUri = "avares://CheckLore.App/Assets/Patterns/topography.svg"; baseSize = 300; opacity = 0.13; return true; // тонкие линии — крупнее и заметнее
            default: return false;
        }
    }

    private static Color GetThemeTextColor()
    {
        try
        {
            if (Application.Current?.Resources.TryGetResource("AppText", Application.Current.ActualThemeVariant, out var v) == true
                && v is ISolidColorBrush b) return b.Color;
            if (Application.Current?.Resources.TryGetResource("AppText", null, out v) == true
                && v is ISolidColorBrush b2) return b2.Color;
        }
        catch { }
        return Color.Parse("#808080");
    }

    private static (Bitmap bmp, int w, int h)? RenderSvgPatternTile(string assetUri, int baseSize, Color tint)
    {
        try
        {
            using var stream = AssetLoader.Open(new Uri(assetUri));
            using var svg = new Svg.Skia.SKSvg();
            var pic = svg.Load(stream);
            if (pic == null) return null;
            var cull = pic.CullRect;
            var srcW = cull.Width > 0 ? cull.Width : baseSize;
            var srcH = cull.Height > 0 ? cull.Height : baseSize;

            // сохраняем пропорции (иначе паттерны вроде сот искажаются)
            var scale = baseSize / Math.Max(srcW, srcH);
            var w = Math.Max(8, (int)Math.Round(srcW * scale));
            var h = Math.Max(8, (int)Math.Round(srcH * scale));

            using var skBmp = new SKBitmap(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
            using (var canvas = new SKCanvas(skBmp))
            {
                canvas.Clear(SKColors.Transparent);
                canvas.Scale((float)(w / srcW), (float)(h / srcH));
                canvas.DrawPicture(pic);
            }

            // перекрасить в цвет темы, сохраняя альфу (unpremul для корректного тона)
            var pixels = skBmp.Pixels;
            for (int i = 0; i < pixels.Length; i++)
            {
                var p = pixels[i];
                var a = p.Alpha;
                if (a == 0) continue;
                pixels[i] = (new SKColor(tint.R, tint.G, tint.B, a)).WithAlpha(a);
            }
            skBmp.Pixels = pixels;

            using var data = skBmp.Encode(SKEncodedImageFormat.Png, 100);
            using var ms = new System.IO.MemoryStream(data.ToArray());
            return (new Bitmap(ms), w, h);
        }
        catch
        {
            return null;
        }
    }

    private static bool HasResource(string key)
        => Application.Current?.Resources.TryGetResource(key, Application.Current.ActualThemeVariant, out _) == true
           || Application.Current?.Resources.TryGetResource(key, null, out _) == true;

    private static bool TryGetBrushResource(string key, out IBrush brush)
    {
        brush = Brushes.Transparent;
        if (Application.Current?.Resources.TryGetResource(key, Application.Current.ActualThemeVariant, out var res) == true
            && res is IBrush b)
        { brush = b; return true; }
        if (Application.Current?.Resources.TryGetResource(key, null, out res) == true && res is IBrush b2)
        { brush = b2; return true; }
        return false;
    }

    private string GetAccentHex()
    {
        if (Application.Current?.Resources.TryGetValue("AppAccent", out var value) == true &&
            value is ISolidColorBrush brush)
            return brush.Color.ToString();
        return "#4c8dff";
    }

    private void OnContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (e.Handled) return;
        if (_board == null) return;

        // Не показывать меню холста при ПКМ по карточке/папке — у них своё меню.
        var src = e.Source as Control;
        if (src?.FindAncestorOfType<CardControl>() != null ||
            src?.FindAncestorOfType<FrameControl>() != null)
            return;

        Point boardPoint;
        if (e.TryGetPosition(this, out var pos))
        {
            boardPoint = ScreenToBoard(pos);
        }
        else if (_lastContextBoardPoint != null)
        {
            boardPoint = _lastContextBoardPoint.Value;
        }
        else
        {
            return;
        }

        e.Handled = true;
        ShowCanvasContextMenu(boardPoint);
    }

    private void ShowCanvasContextMenu(Point boardPoint)
    {
        var menu = new ContextMenu();
        AddMenu(menu, Loc.T("ctx_new_note"), () => CreateCard("note", boardPoint));
        AddMenu(menu, Loc.T("ctx_new_para"), () => CreateCard("paragraph", boardPoint));
        AddMenu(menu, Loc.T("ctx_new_tome"), () => _ = CreateTomeAsync(boardPoint));
        AddMenu(menu, Loc.T("ctx_new_checklist"), () => _ = CreateChecklistAsync(boardPoint));
        AddMenu(menu, Loc.T("ctx_new_link"), () => CreateCard("link", boardPoint));
        AddMenu(menu, Loc.T("ctx_new_image"), () => _ = AddImageAsync(boardPoint));
        AddMenu(menu, Loc.T("type_image") + "…", () => CreateCard("image", boardPoint, blankImage: true));
        AddMenu(menu, "——", null);
        AddMenu(menu, Loc.T("ctx_new_frame"), () => CreateCard("folder", boardPoint));
        AddMenu(menu, "——", null);
        AddMenu(menu, Loc.T("menu_fit"), () => FitToView());
        AddMenu(menu, Loc.T("menu_zoom_100"), ZoomReset);
        menu.Open(this);
    }

    private void AttachCardContextMenu(Control control, CardItemVm vm)
    {
        control.ContextRequested += (_, e) =>
        {
            e.Handled = true;
            _selected.Clear();
            _selected.Add(vm.Id);
            UpdateSelectionVisual();
            NotifySelectionChanged();
            ShowCardContextMenu(control, vm);
        };
    }

    private void AttachFrameContextMenu(Control control, CardItemVm vm)
    {
        control.ContextRequested += (_, e) =>
        {
            e.Handled = true;
            _selected.Clear();
            _selected.Add(vm.Id);
            UpdateSelectionVisual();
            NotifySelectionChanged();

            var menu = new ContextMenu();
            AddMenu(menu, Loc.T("folder_window_title"), () => OpenFolderWindow(vm.Model));
            var create = new MenuItem { Header = Loc.T("m_add_card") };
            void AddCreate(string label, string type)
            {
                var mi = new MenuItem { Header = label };
                mi.Click += (_, _) => CreateCardInFolder(vm.Id, type);
                create.Items.Add(mi);
            }
            AddCreate(Loc.T("ctx_new_note"), "note");
            AddCreate(Loc.T("ctx_new_para"), "paragraph");
            AddCreate(Loc.T("ctx_new_tome"), "tome");
            AddCreate(Loc.T("tool_checklist"), "checklist");
            AddCreate(Loc.T("ctx_new_link"), "link");
            AddCreate(Loc.T("ctx_new_image"), "image");
            menu.Items.Add(create);

            var view = new MenuItem { Header = Loc.T("folder_view_mode") };
            void AddView(string label, string mode)
            {
                var mi = new MenuItem { Header = label };
                mi.Click += (_, _) =>
                {
                    vm.Model.FolderLayout = mode;
                    MarkChanged();
                    if (_openFolderWindows.TryGetValue(vm.Id, out var fw)) fw.RefreshContents();
                    RefreshFolderPreviews();
                };
                view.Items.Add(mi);
            }
            AddView(Loc.T("folder_view_large"), "large");
            AddView(Loc.T("folder_view_medium"), "medium");
            AddView(Loc.T("folder_view_small"), "small");
            AddView(Loc.T("folder_view_list"), "list");
            menu.Items.Add(view);

            AddMenu(menu, vm.IsCollapsed ? Loc.T("frame_expand") : Loc.T("frame_collapse"), () =>
            {
                vm.Model.Collapsed = !vm.IsCollapsed;
                vm.Refresh();
                if (control is FrameControl fc) fc.ApplyState();
                RefreshFolderPreviews();
                MarkChanged();
            });
            AddMenu(menu, Loc.T("frame_rename"), () => _ = RenameFrameAsync(vm.Model));
            AddMenu(menu, "——", null);
            AddMenu(menu, Loc.T("frame_delete"), () => DeleteItem(vm.Model));
            menu.Open(control);
        };
    }

    private void ShowCardContextMenu(Control anchor, CardItemVm vm)
    {
        var menu = new ContextMenu();
        var item = vm.Model;

        if (vm.IsTome || vm.IsLink || vm.IsImage)
            AddMenu(menu, Loc.T("ctx_open"), () => _ = OpenItemAsync(vm));

        AddMenu(menu, Loc.T("ctx_edit"), () => _ = EditItemAsync(vm));
        AddMenu(menu, Loc.T("ctx_duplicate"), () => DuplicateItem(item));

        // Статус (подменю)
        if (_board != null && item.Type != "frame")
        {
            var statusRoot = new MenuItem { Header = Loc.T("ctx_status") };
            foreach (var st in GetAllStatuses())
            {
                var sid = st.Id;
                var mi = new MenuItem { Header = (sid == (item.Status ?? "todo") ? "✓ " : "   ") + (st.Title ?? st.Label ?? sid) };
                mi.Click += (_, _) => { item.Status = sid; item.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); MarkChanged(); };
                statusRoot.Items.Add(mi);
            }
            menu.Items.Add(statusRoot);
        }

        AddMenu(menu, "——", null);
        AddMenu(menu, Loc.T("ctx_copy"), () => CopySelection());
        if (_clipboard.Count > 0)
            AddMenu(menu, Loc.T("ctx_paste"), () => PasteClipboard());

        if (item.Type != "frame" && item.Type != "folder")
        {
            AddMenu(menu, Loc.T("ctx_hide"), () => MoveToInbox(item));
            var locked = item.Locked == true;
            AddMenu(menu, locked ? Loc.T("ctx_unlock") : Loc.T("ctx_lock"), () => { item.Locked = locked ? null : true; MarkChanged(); });
        }

        AddMenu(menu, "——", null);
        AddMenu(menu, Loc.T("ctx_delete"), () => DeleteItem(item));
        menu.Open(anchor);
    }

    private List<StatusDefinition> GetAllStatuses()
    {
        var list = new List<StatusDefinition>
        {
            new() { Id = "todo",        Label = Loc.StatusTitle("todo"),        Title = Loc.StatusTitle("todo"),        Color = "#6b7280" },
            new() { Id = "in_progress", Label = Loc.StatusTitle("in_progress"), Title = Loc.StatusTitle("in_progress"), Color = "#3b82f6" },
            new() { Id = "done",        Label = Loc.StatusTitle("done"),        Title = Loc.StatusTitle("done"),        Color = "#22c55e" },
            new() { Id = "cancelled",   Label = Loc.StatusTitle("cancelled"),   Title = Loc.StatusTitle("cancelled"),   Color = "#ef4444" },
        };
        if (_board?.Statuses != null)
        {
            foreach (var s in _board.Statuses)
            {
                if (s == null || string.IsNullOrWhiteSpace(s.Id)) continue;
                if (list.Any(b => b.Id == s.Id)) continue;
                list.Add(new StatusDefinition { Id = s.Id, Label = s.Label ?? s.Title ?? s.Id, Title = s.Title ?? s.Label ?? s.Id, Color = s.Color ?? "#6b7280" });
            }
        }
        return list;
    }

    private static void AddMenu(ContextMenu menu, string header, Action? action)
    {
        if (header == "——")
        {
            menu.Items.Add(new Separator());
            return;
        }

        var item = new MenuItem { Header = header };
        if (action != null) item.Click += (_, _) => action();
        menu.Items.Add(item);
    }

    public CardItemVm? TryGetVm(string id)
    {
        if (_controlsById.TryGetValue(id, out var ctl) && ctl is CardControl cc && cc.DataContext is CardItemVm vm)
            return vm;
        // also check frames? items are CardControl
        return null;
    }

    public Task OpenItemByIdAsync(string id)
    {
        var vm = TryGetVm(id);
        if (vm != null) return OpenItemAsync(vm);
        var item = _board?.Items.FirstOrDefault(i => i.Id == id);
        return item != null ? EditItemDirectAsync(item) : Task.CompletedTask;
    }

    public Task EditItemByIdAsync(string id)
    {
        var vm = TryGetVm(id);
        if (vm != null) return EditItemAsync(vm);
        var item = _board?.Items.FirstOrDefault(i => i.Id == id);
        return item != null ? EditItemDirectAsync(item) : Task.CompletedTask;
    }

    private async Task EditItemDirectAsync(CardItem item)
    {
        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner == null || _board == null) return;

        if (item.Type == "note")
        {
            var win = new NoteWindow(item, _board.Statuses);
            void OnSaved(object? _, EventArgs __)
            {
                item.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                RefreshFolderPreviews();
                MarkChanged();
                PendingItemsChanged?.Invoke(this, EventArgs.Empty);
                foreach (var fw in _openFolderWindows.Values) { try { fw.RefreshContents(); } catch { } }
            }
            win.Saved += (_, __) => OnSaved(win, EventArgs.Empty);
            win.Closed += (_, __) => OnSaved(win, EventArgs.Empty);
            win.Show(owner);
            return;
        }

        if (item.Type == "tome")
        {
            if (_appVm == null) return;
            if (string.IsNullOrWhiteSpace(item.FilePath))
            {
                item.FilePath = _appVm.TomeService.Create(item.Id, item.Title ?? Loc.T("tome_default_title"), item.Content ?? "", item.TomeType ?? "markdown");
            }
            var win = new TomeWindow(_appVm, item.FilePath!);
            win.Saved += (_, e) =>
            {
                item.Title = e.Title;
                item.TomeType = string.IsNullOrWhiteSpace(e.TomeType) ? (item.TomeType ?? "markdown") : e.TomeType;
                item.Preview = BuildTomePreview(e.Content, item.TomeType);
                item.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                RefreshFolderPreviews();
                MarkChanged();
                PendingItemsChanged?.Invoke(this, EventArgs.Empty);
                foreach (var fw in _openFolderWindows.Values) { try { fw.RefreshContents(); } catch { } }
            };
            await win.ShowDialog(owner);
            return;
        }

        var dlg = new CardEditDialog(item, _board.Statuses, PickImageForDialogAsync);
        var ok = await dlg.ShowDialog<bool?>(owner);
        if (ok == true)
        {
            item.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            RefreshFolderPreviews();
            MarkChanged();
            PendingItemsChanged?.Invoke(this, EventArgs.Empty);
            foreach (var fw in _openFolderWindows.Values) { try { fw.RefreshContents(); } catch { } }
        }
    }

    public async Task OpenItemAsync(CardItemVm vm)
    {
        switch (vm.Model.Type)
        {
            case "link":
                if (!string.IsNullOrWhiteSpace(vm.Model.Url))
                    OpenExternal(vm.Model.Url);
                break;

            case "image":
                if (string.IsNullOrWhiteSpace(vm.Model.Src))
                    await PickImageForItemAsync(vm);
                else
                    OpenExternal(vm.Model.Src!);
                break;

            case "tome":
                await OpenTomeAsync(vm);
                break;

            default:
                await EditItemAsync(vm);
                break;
        }
    }

    private static void OpenExternal(string target)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = target,
                UseShellExecute = true,
            });
        }
        catch { }
    }

    private async Task EditItemAsync(CardItemVm vm)
    {
        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner == null || _board == null) return;

        if (vm.Model.Type == "note")
        {
            OpenNoteWindow(vm, owner);
            return;
        }

        var dlg = new CardEditDialog(vm.Model, _board.Statuses, PickImageForDialogAsync);
        var ok = await dlg.ShowDialog<bool?>(owner);
        if (ok != true) return;

        vm.Refresh();
        if (_controlsById.TryGetValue(vm.Id, out var ctl) && ctl is CardControl card)
            card.ApplyState();

        UpdateLinks();
        MarkChanged();
    }

    private void OpenNoteWindow(CardItemVm vm, Window owner)
    {
        if (_openNoteWindows.TryGetValue(vm.Id, out var existing))
        {
            try { existing.Activate(); return; } catch { _openNoteWindows.Remove(vm.Id); }
        }

        var win = new NoteWindow(vm.Model, _board!.Statuses);
        void OnSaved(object? _, NoteSavedEventArgs __)
        {
            vm.Refresh();
            if (_controlsById.TryGetValue(vm.Id, out var ctl) && ctl is CardControl card)
                card.ApplyState();
            MarkChanged();
        }
        win.Saved += OnSaved;
        win.Closed += (_, _) =>
        {
            win.Saved -= OnSaved;
            _openNoteWindows.Remove(vm.Id);
            vm.Refresh();
            if (_controlsById.TryGetValue(vm.Id, out var ctl) && ctl is CardControl card)
                card.ApplyState();
            MarkChanged();
        };
        _openNoteWindows[vm.Id] = win;
        win.Show(owner);
    }

    private async Task<string?> PickImageForDialogAsync()
    {
        var path = await PickImageFileAsync();
        return path is null ? null : _appVm?.ImageService.Import(path);
    }

    private async Task PickImageForItemAsync(CardItemVm vm)
    {
        var source = await PickImageFileAsync();
        if (source is null) return;
        var imported = _appVm?.ImageService.Import(source);
        if (imported is null) return;

        vm.Model.Src = imported;
        vm.Model.Title = string.IsNullOrWhiteSpace(vm.Model.Title)
            ? System.IO.Path.GetFileName(source)
            : vm.Model.Title;
        vm.Refresh();
        if (_controlsById.TryGetValue(vm.Id, out var ctl) && ctl is CardControl card)
            card.ApplyState();
        MarkChanged();
    }

    private async Task<string?> PickImageFileAsync()
    {
        var top = TopLevel.GetTopLevel(this);
        if (top?.StorageProvider is null) return null;

        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Loc.T("pick_image_title"),
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType(Loc.T("filetype_images"))
                {
                    Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.gif", "*.bmp", "*.webp", "*.svg" },
                },
            },
        });

        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    private CardItem? CreateCard(string type, Point at, bool blankImage = false,
        string? status = null, string? deadline = null, bool openEditor = true,
        string? title = null, bool pendingPlacement = false)
    {
        if (_board == null) return null;

        var (w, h) = type switch
        {
            "note" => (240.0, 160.0),
            "paragraph" => (320.0, 200.0),
            "tome" => (260.0, 150.0),
            "link" => (220.0, 100.0),
            "image" => (220.0, 180.0),
            "frame" => (400.0, 300.0),
            _ => (240.0, 160.0),
        };

        var isFolder = type == "frame" || type == "folder";
        var actualType = type == "frame" ? "folder" : type;
        var item = new CardItem
        {
            Id = "i" + Guid.NewGuid().ToString("N")[..8],
            Type = actualType,
            X = at.X - w / 2,
            Y = at.Y - h / 2,
            W = w,
            H = h,
            Title = title ?? actualType switch
            {
                "note" => Loc.T("new_note_title"),
                "paragraph" => Loc.T("new_paragraph_title"),
                "tome" => Loc.T("new_tome_title"),
                "link" => Loc.T("new_link_title"),
                "image" => blankImage ? "" : Loc.T("type_image"),
                "folder" => Loc.T("frame_default"),
                _ => Loc.T("type_card"),
            },
            Content = actualType == "note" ? Loc.T("note_default_content") : null,
            Status = status ?? (actualType == "note" ? "todo" : null),
            Deadline = deadline,
            Url = actualType == "link" ? "https://example.com" : null,
            Tag = actualType switch
            {
                "note" => Loc.T("tag_note"),
                "paragraph" => Loc.T("tag_paragraph"),
                "link" => Loc.T("tag_link"),
                _ => null,
            },
            CreatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            AutoSize = false,
            Labels = new(),
        };

        if (isFolder)
        {
            // цвет папки адаптируется к теме (через VM/ресурсы), без жёсткого синего
            item.SetFrameColor(null);
            if (item.W < 280) item.W = 280;
            if (item.H < 180) item.H = 180;
        }

        if (pendingPlacement)
        {
            item.PendingPlacement = true;
            _board.Items.Add(item);
            MarkChanged();
            PendingItemsChanged?.Invoke(this, EventArgs.Empty);
            return item;
        }

        _board.Items.Add(item);
        if (isFolder) AddFrame(item);
        else AddCard(item);

        _selected.Clear();
        _selected.Add(item.Id);
        UpdateSelectionVisual();
        NotifySelectionChanged();
        UpdateLinks();
        MarkChanged();

        // Сразу открываем форму редактирования для текстовых карточек.
        var vm = _vms.FirstOrDefault(v => v.Id == item.Id);
        if (openEditor && vm != null && type is "note" or "paragraph" or "link")
            _ = EditItemAsync(vm);

        return item;
    }

    private async Task AddImageAsync(Point at)
    {
        var source = await PickImageFileAsync();
        if (source is null) return;
        var imported = _appVm?.ImageService.Import(source);
        if (imported is null) return;

        if (_board == null) return;

        var item = new CardItem
        {
            Id = "i" + Guid.NewGuid().ToString("N")[..8],
            Type = "image",
            X = at.X - 110,
            Y = at.Y - 90,
            W = 220,
            H = 180,
            Src = imported,
            Title = System.IO.Path.GetFileName(source),
            Tag = "",
            CreatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            AutoSize = false,
            Labels = new(),
        };

        _board.Items.Add(item);
        AddCard(item);
        _selected.Clear();
        _selected.Add(item.Id);
        UpdateSelectionVisual();
        NotifySelectionChanged();
        MarkChanged();
    }

    private async Task CreateTomeAsync(Point at)
    {
        if (_board == null || _appVm == null) return;

        var owner = TopLevel.GetTopLevel(this) as Window;
        var tomeType = "markdown";
        var settings = _appVm.SettingsService.Load();
        if (owner != null)
        {
            var picker = new TomeTypeDialog(settings.TomeType ?? "markdown");
            var chosen = await picker.ShowDialog<string?>(owner);
            if (chosen == null) return; // отмена
            tomeType = chosen;
            settings.TomeType = tomeType;
            _appVm.SettingsService.Save(settings);
        }

        var id = "t" + Guid.NewGuid().ToString("N")[..8];
        var title = Loc.T("tome_default_title");
        var filePath = _appVm.TomeService.Create(id, title, "", tomeType);

        var item = new CardItem
        {
            Id = id,
            Type = "tome",
            X = at.X - 130,
            Y = at.Y - 75,
            W = 260,
            H = 150,
            Title = title,
            Preview = Loc.T("empty_tome_preview"),
            FilePath = filePath,
            TomeType = tomeType,
            Tag = "",
            CreatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            AutoSize = false,
            Labels = new(),
        };

        _board.Items.Add(item);
        AddCard(item);
        _selected.Clear();
        _selected.Add(item.Id);
        UpdateSelectionVisual();
        NotifySelectionChanged();
        MarkChanged();

        var vm = _vms.FirstOrDefault(v => v.Id == item.Id);
        if (vm != null) await OpenTomeAsync(vm);
    }

    private static string BuildTomePreview(string content, string? tomeType)
    {
        var type = (tomeType ?? "markdown").Trim().ToLowerInvariant();
        if (type == "checklist")
        {
            var items = new List<string>();
            foreach (var raw in (content ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                var t = raw.TrimStart();
                bool done = false, isTask = false;
                if (t.StartsWith("- [x]", StringComparison.OrdinalIgnoreCase) || t.StartsWith("* [x]", StringComparison.OrdinalIgnoreCase))
                { done = true; isTask = true; t = t.Length > 5 ? t[5..].TrimStart() : ""; }
                else if (t.StartsWith("- [ ]", StringComparison.Ordinal) || t.StartsWith("* [ ]", StringComparison.Ordinal))
                { isTask = true; t = t.Length > 5 ? t[5..].TrimStart() : ""; }
                if (!isTask) continue;
                if (t.StartsWith("★") || t.StartsWith("⭐")) t = t[1..].TrimStart();
                if (t.Length > 42) t = t[..42] + "…";
                items.Add((done ? "☑ " : "☐ ") + t);
                if (items.Count >= 6) break;
            }
            return items.Count > 0 ? string.Join("\n", items) : Loc.T("empty_checklist_short");
        }

        if (type == "outline")
        {
            var lines = (content ?? "").Replace("\r\n", "\n").Split('\n')
                .Select(l => l.TrimEnd())
                .Where(l => !string.IsNullOrWhiteSpace(l))
                .Take(6)
                .Select(l =>
                {
                    var s = l.TrimStart('-', '*', '•', ' ').Trim();
                    return s.Length > 48 ? "• " + s[..48] + "…" : "• " + s;
                });
            var text = string.Join("\n", lines);
            return text.Length > 0 ? text : Loc.T("empty_outline_short");
        }

        return Core.Services.TomeService.PlainText(content, 220);
    }

    private async Task OpenTomeAsync(CardItemVm vm)
    {
        if (_appVm == null) return;
        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner == null) return;

        if (string.IsNullOrWhiteSpace(vm.Model.FilePath))
        {
            var id = string.IsNullOrWhiteSpace(vm.Model.Id)
                ? "t" + Guid.NewGuid().ToString("N")[..8]
                : vm.Model.Id;
            vm.Model.FilePath = _appVm.TomeService.Create(
                id, vm.Model.Title ?? Loc.T("tome_default_title"), vm.Model.Content ?? "", vm.Model.TomeType ?? "markdown");
            vm.Model.TomeType ??= "markdown";
            MarkChanged();
        }

        var win = new TomeWindow(_appVm, vm.Model.FilePath!);
        win.Saved += (_, e) =>
        {
            vm.Model.Title = e.Title;
            vm.Model.TomeType = string.IsNullOrWhiteSpace(e.TomeType) ? (vm.Model.TomeType ?? "markdown") : e.TomeType;
            vm.Model.Preview = BuildTomePreview(e.Content, vm.Model.TomeType);
            vm.Refresh();
            if (_controlsById.TryGetValue(vm.Id, out var ctl) && ctl is CardControl card)
                card.ApplyState();
            MarkChanged();
        };

        await win.ShowDialog(owner);
    }

    private async Task CreateChecklistAsync(Point at)
    {
        if (_board == null || _appVm == null) return;

        var id = "t" + Guid.NewGuid().ToString("N")[..8];
        var title = Loc.T("checklist_new_title");
        const string tomeType = "checklist";
        var filePath = _appVm.TomeService.Create(id, title, "", tomeType);

        var item = new CardItem
        {
            Id = id,
            Type = "tome",
            X = at.X - 130,
            Y = at.Y - 75,
            W = 260,
            H = 170,
            Title = title,
            Preview = Loc.T("empty_checklist_preview"),
            FilePath = filePath,
            TomeType = tomeType,
            Tag = "",
            CreatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            AutoSize = false,
            Labels = new(),
        };

        _board.Items.Add(item);
        AddCard(item);
        _selected.Clear();
        _selected.Add(item.Id);
        UpdateSelectionVisual();
        NotifySelectionChanged();
        MarkChanged();

        var vm = _vms.FirstOrDefault(v => v.Id == item.Id);
        if (vm != null) await OpenTomeAsync(vm);
    }

    public async Task RenameFrameAsync(CardItem frame)
    {
        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner == null) return;

        var dlg = new RenamePromptDialog(frame.Title ?? Loc.T("frame_default"));
        if (await dlg.ShowDialog<bool?>(owner) == true && !string.IsNullOrWhiteSpace(dlg.NewName))
        {
            frame.Title = dlg.NewName;
            var vm = _vms.FirstOrDefault(v => v.Id == frame.Id);
            vm?.Refresh();
            RefreshFolderPreviews();
            MarkChanged();
        }
    }

    public void DeleteItem(CardItem model) => _ = DeleteItemAsync(model);

    private async Task DeleteItemAsync(CardItem model)
    {
        if (_board == null) return;
        var owner = TopLevel.GetTopLevel(this) as Window;

        if (model.Type == "folder" || model.Type == "frame")
        {
            if (owner != null)
            {
                var res = await MessageBoxHelper.ConfirmAsync(owner,
                    Loc.T("frame_delete_title"),
                    Loc.T("frame_delete_confirm_msg"));
                if (!res) return;
            }
            DeleteFolderAndRestoreContents(model);
            return;
        }

        if (owner != null)
        {
            var title = string.IsNullOrWhiteSpace(model.Title) ? Loc.T("card_delete_generic") : $"«{model.Title}»";
            var res = await MessageBoxHelper.ConfirmAsync(owner, Loc.T("card_delete_title"), Loc.F("card_delete_msg", title));
            if (!res) return;
        }
        DeleteItemSilent(model);
    }

    private void DeleteFolderAndRestoreContents(CardItem folder)
    {
        if (_board == null) return;
        CloseFolderWindowIfOpen(folder.Id);
        var contents = _board.Items.Where(i => i.FolderId == folder.Id).ToList();
        var baseX = folder.X + folder.W + 20;
        var baseY = folder.Y + 30;
        var idx = 0;
        foreach (var it in contents)
        {
            it.FolderId = null;
            it.X = baseX;
            it.Y = baseY + idx * 30;
            idx++;
        }
        DeleteItemSilent(folder);
        // re-add restored items to canvas
        foreach (var it in contents)
        {
            if (_controlsById.ContainsKey(it.Id)) continue;
            AddCard(it);
        }
        _selected.Clear();
        UpdateSelectionVisual();
        NotifySelectionChanged();
        UpdateLinks();
        RefreshFolderPreviews();
        RefreshOpenFolderWindows();
        MarkChanged();
    }

    private void DeleteItemSilent(CardItem model)
    {
        if (_board == null) return;

        if (model.Type == "folder" || model.Type == "frame")
            CloseFolderWindowIfOpen(model.Id);

        _board.Items.Remove(model);
        _board.Links.RemoveAll(l => l.From == model.Id || l.To == model.Id);
        _selected.Remove(model.Id);

        if (_controlsById.TryGetValue(model.Id, out var ctl))
        {
            _controlsById.Remove(model.Id);
            (_cardsLayer.Children.Contains(ctl) ? _cardsLayer.Children : _framesLayer.Children).Remove(ctl);
        }

        var vm = _vms.FirstOrDefault(v => v.Id == model.Id);
        if (vm != null) _vms.Remove(vm);

        UpdateLinks();
        RefreshFolderPreviews();
        RefreshOpenFolderWindows();
        NotifySelectionChanged();
        MarkChanged();
    }

    public void DuplicateItem(CardItem model)
    {
        if (_board == null) return;

        var clone = JsonSerializer.Deserialize<CardItem>(JsonSerializer.Serialize(model))!;
        clone.Id = "i" + Guid.NewGuid().ToString("N")[..8];
        clone.X += 24;
        clone.Y += 24;
        _board.Items.Add(clone);

        if (clone.Type == "folder" || clone.Type == "frame") AddFrame(clone);
        else AddCard(clone);

        _selected.Clear();
        _selected.Add(clone.Id);
        UpdateSelectionVisual();
        NotifySelectionChanged();
        UpdateLinks();
        MarkChanged();
    }

    public void SelectAll()
    {
        if (_board == null) return;
        _selected.Clear();
        foreach (var item in _board.Items)
        {
            if (!string.IsNullOrWhiteSpace(item.FolderId)) continue;
            _selected.Add(item.Id);
        }
        UpdateSelectionVisual();
        NotifySelectionChanged();
    }

    public void ClearSelection()
    {
        _selected.Clear();
        _linkAnchorId = null;
        UpdateSelectionVisual();
        NotifySelectionChanged();
    }

    public void DeleteSelection() => _ = DeleteSelectionAsync();

    private async Task DeleteSelectionAsync()
    {
        if (_board == null || _selected.Count == 0) return;
        var ids = _selected.ToHashSet();
        var items = _board.Items.Where(i => ids.Contains(i.Id)).ToList();
        if (items.Count == 0) return;

        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner != null)
        {
            var msg = items.Count == 1
                ? Loc.T("delete_selection_one")
                : Loc.F("delete_selection_many", items.Count);
            var res = await MessageBoxHelper.ConfirmAsync(owner, Loc.T("delete_selection_title"), msg);
            if (!res) return;
        }

        foreach (var item in items) DeleteItemSilent(item);
        _selected.Clear();
        UpdateSelectionVisual();
        NotifySelectionChanged();
    }

    public void CopySelection()
    {
        if (_board == null) return;
        _clipboard.Clear();
        foreach (var item in _board.Items.Where(i => _selected.Contains(i.Id)))
            _clipboard.Add(JsonSerializer.Deserialize<CardItem>(JsonSerializer.Serialize(item))!);
    }

    public void PasteClipboard()
    {
        if (_board == null || _clipboard.Count == 0) return;

        _selected.Clear();
        foreach (var source in _clipboard)
        {
            var clone = JsonSerializer.Deserialize<CardItem>(JsonSerializer.Serialize(source))!;
            clone.Id = "i" + Guid.NewGuid().ToString("N")[..8];
            clone.X += 30;
            clone.Y += 30;
            _board.Items.Add(clone);
            if (clone.Type == "frame") AddFrame(clone);
            else AddCard(clone);
            _selected.Add(clone.Id);
        }

        UpdateSelectionVisual();
        NotifySelectionChanged();
        UpdateLinks();
        MarkChanged();
    }

    public void DuplicateSelection()
    {
        CopySelection();
        PasteClipboard();
    }

    public void FitToView(double padding = 100)
    {
        if (_board == null) return;

        var bounds = Bounds;
        if (bounds.Width < 100 || bounds.Height < 100)
            bounds = new Rect(0, 0, 1200, 700);

        var items = _board.Items
            .Where(i => string.IsNullOrWhiteSpace(i.FolderId))
            .ToList();
        if (items.Count == 0)
        {
            _zoom = 1.0;
            _offset = new Point(40, 40);
            ApplyTransform();
            return;
        }

        var minX = items.Min(i => i.X);
        var minY = items.Min(i => i.Y);
        var maxX = items.Max(i => i.X + (i.Type == "folder" || i.Type == "frame" ? i.W : i.W));
        var maxY = items.Max(i => i.Y + (i.Type == "folder" || i.Type == "frame" ? (i.Collapsed == true ? 30 : (i.H > 30 ? i.H : 180)) : i.H));
        var bw = Math.Max(120, maxX - minX);
        var bh = Math.Max(120, maxY - minY);

        var pad = Math.Max(40, padding);
        var sx = (bounds.Width - pad * 2) / bw;
        var sy = (bounds.Height - pad * 2) / bh;
        _zoom = Math.Max(0.15, Math.Min(1.5, Math.Min(sx, sy)));

        var cx = (bounds.Width - bw * _zoom) / 2 - minX * _zoom;
        var cy = (bounds.Height - bh * _zoom) / 2 - minY * _zoom;
        _offset = new Point(cx, cy);

        ApplyTransform();
    }

    // ---------- поиск ----------

    public bool IsSearchActive => !string.IsNullOrWhiteSpace(_searchQuery);
    public int SearchCount => _searchMatches.Count;
    public int SearchIndex => _searchIndex;

    public void Search(string? query)
    {
        _searchQuery = (query ?? "").Trim().ToLowerInvariant();
        _searchMatches.Clear();

        if (_searchQuery.Length > 0)
        {
            foreach (var vm in _vms)
            {
                if (vm.IsFolder) continue;
                var text = string.Join(" ",
                        new[] { vm.Model.Title, vm.Model.Content, vm.Model.Url, vm.Model.Tag, vm.Model.Author }
                            .Where(s => !string.IsNullOrWhiteSpace(s)))
                    .ToLowerInvariant();
                if (text.Contains(_searchQuery, StringComparison.Ordinal))
                    _searchMatches.Add(vm.Id);
            }
        }

        _searchIndex = _searchMatches.Count > 0 ? 0 : -1;
        ApplySearchClasses();
        SearchChanged?.Invoke(this, EventArgs.Empty);
        if (_searchIndex >= 0) CenterOnItem(_searchMatches[_searchIndex]);
    }

    public void SearchNext(int dir = 1)
    {
        if (_searchMatches.Count == 0) return;
        _searchIndex = (_searchIndex + dir + _searchMatches.Count) % _searchMatches.Count;
        ApplySearchClasses();
        SearchChanged?.Invoke(this, EventArgs.Empty);
        CenterOnItem(_searchMatches[_searchIndex]);
    }

    public void ClearSearch()
    {
        _searchQuery = "";
        _searchMatches.Clear();
        _searchIndex = -1;
        ApplySearchClasses();
        SearchChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ApplySearchClasses()
    {
        foreach (var vm in _vms)
        {
            if (vm.IsFolder) continue;
            if (!IsSearchActive)
            {
                vm.IsDimmed = false;
                vm.IsSearchHit = false;
            }
            else if (_searchMatches.Contains(vm.Id))
            {
                vm.IsDimmed = false;
                vm.IsSearchHit = true;
            }
            else
            {
                vm.IsDimmed = true;
                vm.IsSearchHit = false;
            }
        }
    }

    public void CenterOnItem(string id)
    {
        var vm = _vms.FirstOrDefault(v => v.Id == id);
        if (vm == null) return;

        var bounds = Bounds;
        if (bounds.Width < 100 || bounds.Height < 100) return;

        var cx = vm.Model.X + vm.Model.W / 2;
        var cy = vm.Model.Y + vm.Model.H / 2;
        _offset = new Point(bounds.Width / 2 - cx * _zoom, bounds.Height / 2 - cy * _zoom);
        ApplyTransform();
    }

    // ---------- экспорт PNG ----------

    public async Task ExportPngAsync(Window owner)
    {
        if (_board == null) return;

        var items = _board.Items.Where(i => string.IsNullOrWhiteSpace(i.FolderId)).ToList();
        if (items.Count == 0)
        {
            await new InfoDialog(Loc.T("export_png_title"), Loc.T("export_png_empty")).ShowDialog(owner);
            return;
        }

        const double padding = 40;
        var minX = items.Min(i => i.X);
        var minY = items.Min(i => i.Y);
        var maxX = items.Max(i => Math.Max(i.X + i.W, i.X));
        var maxY = items.Max(i => Math.Max(i.Y + (i.Collapsed == true ? 28 : i.H), i.Y));
        var width = Math.Max(200, maxX - minX + padding * 2);
        var height = Math.Max(200, maxY - minY + padding * 2);

        // Ограничение размера, чтобы не получить гигантский bitmap.
        var scale = Math.Min(1.0, Math.Min(12000.0 / width, 12000.0 / height));
        var pixelW = Math.Max(1, (int)Math.Ceiling(width * scale));
        var pixelH = Math.Max(1, (int)Math.Ceiling(height * scale));

        var prevTransform = _boardSurface.RenderTransform;
        var prevSelected = _selected.ToList();
        var prevSearch = _vms.Where(v => !v.IsFrame).Select(v => (v, v.IsSearchHit, v.IsDimmed)).ToList();

        try
        {
            // Убираем служебные подсветки.
            _selected.Clear();
            UpdateSelectionVisual();
            foreach (var (v, _, _) in prevSearch) { v.IsSearchHit = false; v.IsDimmed = false; }

            var bg = TryGetBrushColor("AppBoardBg", Color.Parse("#404040"));
            _boardSurface.Background = new SolidColorBrush(bg);
            _boardSurface.RenderTransform = new MatrixTransform(
                Matrix.CreateScale(scale, scale) *
                Matrix.CreateTranslation((-minX + padding) * scale, (-minY + padding) * scale));
            _boardSurface.Width = InfiniteSize;
            _boardSurface.Height = InfiniteSize;
            _boardSurface.Measure(new Size(width * scale, height * scale));
            _boardSurface.Arrange(new Rect(0, 0, width * scale, height * scale));
            _boardSurface.UpdateLayout();

            var dpi = new Vector(96, 96);
            using var rtb = new RenderTargetBitmap(new PixelSize(pixelW, pixelH), dpi);
            rtb.Render(_boardSurface);

            var safeName = SanitizeFileName(_board.Name ?? "board") + ".png";
            var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = Loc.T("export_png_save_title"),
                SuggestedFileName = safeName,
                DefaultExtension = "png",
                FileTypeChoices = new[]
                {
                    new FilePickerFileType("PNG") { Patterns = new[] { "*.png" } },
                },
            });

            if (file == null) return;

            await using (var stream = await file.OpenWriteAsync())
            {
#pragma warning disable CS0618 // Avalonia API migration; current overload works in 11.3
                rtb.Save(stream);
#pragma warning restore CS0618
            }

            var path = file.TryGetLocalPath();
            await new InfoDialog(Loc.T("export_png_title"),
                Loc.T("export_png_done") + (path != null ? "\n\n" + path : "")).ShowDialog(owner);
        }
        catch (Exception ex)
        {
            await new InfoDialog(Loc.T("export_png_title"), Loc.F("export_png_failed", ex.Message)).ShowDialog(owner);
        }
        finally
        {
            _boardSurface.Background = Brushes.Transparent;
            _boardSurface.RenderTransform = prevTransform;
            _boardSurface.Width = InfiniteSize;
            _boardSurface.Height = InfiniteSize;
            ApplyTransform();

            _selected.Clear();
            foreach (var id in prevSelected) _selected.Add(id);
            UpdateSelectionVisual();

            foreach (var (v, hit, dim) in prevSearch) { v.IsSearchHit = hit; v.IsDimmed = dim; }
            NotifySelectionChanged();
        }
    }

    private static Color TryGetBrushColor(string key, Color fallback)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var value) == true &&
            value is ISolidColorBrush brush)
            return brush.Color;
        return fallback;
    }

    private static string SanitizeFileName(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return string.IsNullOrWhiteSpace(name) ? "board" : name;
    }

    // ---------- фильтры ----------

    public BoardFilterState Filters => _filters;
    public bool IsFilterActive => _filters.IsActive;

    public (List<string> Tags, List<string> Authors) GetFilterOptions()
    {
        var tags = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var authors = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var vm in _vms)
        {
            if (vm.IsFolder) continue;
            if (!string.IsNullOrWhiteSpace(vm.Model.Tag)) tags.Add(vm.Model.Tag!);
            if (!string.IsNullOrWhiteSpace(vm.Model.Author)) authors.Add(vm.Model.Author!);
        }
        return (tags.ToList(), authors.ToList());
    }

    public (int Shown, int Total) ApplyFilters(BoardFilterState? filters = null)
    {
        if (filters != null) _filters = filters;
        var shown = 0;
        var total = 0;

        foreach (var vm in _vms)
        {
            if (vm.IsFolder) continue;
            total++;
            var passes = !IsFilterActive || ItemPassesFilter(vm.Model);
            vm.IsFilteredOut = !passes;
            if (passes) shown++;
        }

        FiltersChanged?.Invoke(this, EventArgs.Empty);
        return (shown, total);
    }

    private bool ItemPassesFilter(CardItem item)
    {
        if (!string.IsNullOrWhiteSpace(_filters.Type) &&
            !string.Equals(item.Type, _filters.Type, StringComparison.OrdinalIgnoreCase))
            return false;
        if (!string.IsNullOrWhiteSpace(_filters.Tag) &&
            !string.Equals(item.Tag ?? "", _filters.Tag, StringComparison.OrdinalIgnoreCase))
            return false;
        if (!string.IsNullOrWhiteSpace(_filters.Author) &&
            !string.Equals(item.Author ?? "", _filters.Author, StringComparison.OrdinalIgnoreCase))
            return false;

        if (!string.IsNullOrWhiteSpace(_filters.Deadline))
        {
            if (_filters.Deadline == "nodeadline")
            {
                if (!string.IsNullOrWhiteSpace(item.Deadline)) return false;
            }
            else
            {
                if (string.IsNullOrWhiteSpace(item.Deadline)) return false;
                if (!DeadlineFmt.TryParse(item.Deadline, out var dl)) return false;
                var today = DateTime.Today;
                if (_filters.Deadline == "overdue")
                {
                    if (dl.Date >= today) return false;
                }
                else if (_filters.Deadline == "today")
                {
                    if (dl.Date != today) return false;
                }
                else if (_filters.Deadline == "week")
                {
                    var weekEnd = today.AddDays(7);
                    if (dl.Date < today || dl.Date >= weekEnd) return false;
                }
            }
        }

        return true;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);

        if (ctrl && e.Key == Key.Z)
        {
            e.Handled = true;
            if (shift) Redo();
            else Undo();
        }
        else if (ctrl && e.Key == Key.Y)
        {
            e.Handled = true;
            Redo();
        }
        else if (!ctrl && !shift && e.Key == Key.V)
        {
            e.Handled = true;
            SetTool(BoardTool.Select);
        }
        else if (!ctrl && !shift && e.Key == Key.H)
        {
            e.Handled = true;
            SetTool(BoardTool.Pan);
        }
        else if (!ctrl && !shift && e.Key == Key.Z)
        {
            e.Handled = true;
            SetTool(BoardTool.Zoom);
        }
        else if (!ctrl && !shift && e.Key == Key.N)
        {
            e.Handled = true;
            SetTool(BoardTool.Note);
        }
        else if (!ctrl && !shift && e.Key == Key.P)
        {
            e.Handled = true;
            SetTool(BoardTool.Paragraph);
        }
        else if (!ctrl && !shift && e.Key == Key.B)
        {
            e.Handled = true;
            SetTool(BoardTool.Tome);
        }
        else if (!ctrl && !shift && e.Key == Key.L)
        {
            e.Handled = true;
            SetTool(BoardTool.Link);
        }
        else if (!ctrl && !shift && e.Key == Key.R)
        {
            e.Handled = true;
            SetTool(BoardTool.Frame);
        }
        else if (!ctrl && !shift && e.Key == Key.I)
        {
            e.Handled = true;
            SetTool(BoardTool.Image);
        }
        else if (ctrl && e.Key == Key.S)
        {
            e.Handled = true;
            SaveRequested?.Invoke(this, EventArgs.Empty);
        }
        else if (ctrl && e.Key == Key.A)
        {
            e.Handled = true;
            SelectAll();
        }
        else if (ctrl && e.Key == Key.C)
        {
            e.Handled = true;
            CopySelection();
        }
        else if (ctrl && e.Key == Key.V)
        {
            e.Handled = true;
            PasteClipboard();
        }
        else if (ctrl && e.Key == Key.D)
        {
            e.Handled = true;
            DuplicateSelection();
        }
        else if (ctrl && e.Key == Key.D0)
        {
            e.Handled = true;
            ZoomReset();
        }
        else if (ctrl && e.Key == Key.D1)
        {
            e.Handled = true;
            FitToView();
        }
        else if (ctrl && (e.Key == Key.OemPlus || e.Key == Key.Add))
        {
            e.Handled = true;
            ZoomIn();
        }
        else if (ctrl && (e.Key == Key.OemMinus || e.Key == Key.Subtract))
        {
            e.Handled = true;
            ZoomOut();
        }
        else if (e.Key == Key.Delete)
        {
            e.Handled = true;
            DeleteSelection();
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            ClearSelection();
        }
        else if (!ctrl && !shift && e.Key == Key.F)
        {
            e.Handled = true;
            FitToView();
        }
    }
}
