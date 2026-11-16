using System;
using System.Collections.Generic;
using Avalonia.Threading;
using CheckLore.App.Services;
using CheckLore.Core.Models;
using CheckLore.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CheckLore.App.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    public WorkspaceService Workspace { get; }
    public SettingsService SettingsService { get; }
    public StateService StateService { get; }
    public BoardService BoardService { get; }
    public TomeService TomeService { get; }
    public ImageService ImageService { get; }

    public AppSettings Settings { get; private set; }

    [ObservableProperty] private string _currentTheme = "sepia";
    [ObservableProperty] private string _language = "ru";
    [ObservableProperty] private bool _isWelcomeVisible = true;
    [ObservableProperty] private string _windowTitle = "CheckLore";
    [ObservableProperty] private string _boardInfo = "";
    [ObservableProperty] private bool _isDirty;
    [ObservableProperty] private string _statusText = "";

    [ObservableProperty] private double _welcomeBlob1X = 120;
    [ObservableProperty] private double _welcomeBlob1Y = 80;
    [ObservableProperty] private double _welcomeBlob2X = 980;
    [ObservableProperty] private double _welcomeBlob2Y = 420;
    [ObservableProperty] private double _welcomeBlob3X = 520;
    [ObservableProperty] private double _welcomeBlob3Y = 620;

    [ObservableProperty] private string? _currentBoardId;
    [ObservableProperty] private Board? _currentBoard;

    public bool HasBoard => CurrentBoard != null;
    public bool IsBoardOpen => HasBoard;

    public event EventHandler? BoardSaved;

    private readonly DispatcherTimer _autosaveTimer;

    public MainWindowViewModel(
        WorkspaceService workspace,
        SettingsService settingsService,
        StateService stateService,
        BoardService boardService,
        TomeService tomeService,
        ImageService imageService)
    {
        Workspace = workspace;
        SettingsService = settingsService;
        StateService = stateService;
        BoardService = boardService;
        TomeService = tomeService;
        ImageService = imageService;

        Settings = settingsService.Load();
        _language = Settings.Language;
        _currentTheme = Settings.Theme;
        RandomizeWelcomeBlobs();

        _autosaveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
        _autosaveTimer.Tick += (_, _) =>
        {
            _autosaveTimer.Stop();
            SaveCurrentBoard(showStatus: false);
        };

        // Авто-открытие последней доски, если в настройках так указано
        if (Settings.WelcomeScreen == "last")
        {
            var st = stateService.Load();
            if (!string.IsNullOrEmpty(st.LastBoardId))
                TryOpenBoard(st.LastBoardId);
        }
    }

    public bool TryOpenBoard(string id)
    {
        var board = BoardService.Load(id);
        if (board == null) return false;

        CurrentBoardId = id;
        CurrentBoard = board;
        BoardInfo = board.Name;
        WindowTitle = "CheckLore — " + board.Name;
        IsWelcomeVisible = false;
        IsDirty = false;
        StatusText = "";
        BoardService.SetLastBoard(id);
        OnPropertyChanged(nameof(HasBoard));
        OnPropertyChanged(nameof(IsBoardOpen));
        return true;
    }

    public void CreateAndOpenBoard(string name, string? template)
    {
        var (id, board) = BoardService.Create(name, template);
        CurrentBoardId = id;
        CurrentBoard = board;
        BoardInfo = board.Name;
        WindowTitle = "CheckLore — " + board.Name;
        IsWelcomeVisible = false;
        IsDirty = false;
        StatusText = "";
        BoardService.SetLastBoard(id);
        OnPropertyChanged(nameof(HasBoard));
        OnPropertyChanged(nameof(IsBoardOpen));
    }

    public void GoToWelcome()
    {
        if (IsDirty) SaveCurrentBoard(showStatus: false);

        CurrentBoardId = null;
        CurrentBoard = null;
        BoardInfo = "";
        WindowTitle = "CheckLore";
        IsWelcomeVisible = true;
        IsDirty = false;
        StatusText = "";
        OnPropertyChanged(nameof(HasBoard));
        OnPropertyChanged(nameof(IsBoardOpen));
    }

    public void ResumeLast()
    {
        var st = StateService.Load();
        if (string.IsNullOrEmpty(st.LastBoardId)) return;
        TryOpenBoard(st.LastBoardId);
    }

    public void MarkDirty()
    {
        IsDirty = true;
        StatusText = Loc.T("status_changed");
        _autosaveTimer.Stop();
        _autosaveTimer.Start();
    }

    public bool SaveCurrentBoard(bool showStatus = true)
    {
        if (CurrentBoard is null || string.IsNullOrEmpty(CurrentBoardId)) return false;

        var ok = BoardService.Save(CurrentBoardId, CurrentBoard);
        if (ok)
        {
            IsDirty = false;
            StatusText = showStatus ? Loc.F("status_saved", DateTime.Now.ToString("HH:mm:ss")) : "";
            BoardService.SetLastBoard(CurrentBoardId);
            BoardSaved?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            StatusText = Loc.T("status_save_failed");
        }
        return ok;
    }

    public void ApplySettings(AppSettings settings)
    {
        Settings = settings;
        Language = settings.Language;
        CurrentTheme = settings.Theme;
        SettingsService.Save(settings);
    }

    public void SetTheme(string themeKey)
    {
        Settings.Theme = themeKey;
        CurrentTheme = themeKey;
        SettingsService.Save(Settings);
        Services.ThemeService.Apply(themeKey);
        RandomizeWelcomeBlobs();
    }

    public void RandomizeWelcomeBlobs(double? areaWidth = null, double? areaHeight = null)
    {
        var rnd = Random.Shared;
        var w = Math.Max(1, areaWidth ?? 1920);
        var h = Math.Max(1, areaHeight ?? 1080);

        var blobs = new (double Size, Action<double, double> Set)[]
        {
            (420, (x, y) => { WelcomeBlob1X = x; WelcomeBlob1Y = y; }),
            (360, (x, y) => { WelcomeBlob2X = x; WelcomeBlob2Y = y; }),
            (320, (x, y) => { WelcomeBlob3X = x; WelcomeBlob3Y = y; }),
        };

        var placed = new List<(double Cx, double Cy, double R)>();

        foreach (var (size, set) in blobs)
        {
            var maxX = Math.Max(0, w - size);
            var maxY = Math.Max(0, h - size);
            double x = 0, y = 0;

            for (var attempt = 0; attempt < 40; attempt++)
            {
                x = rnd.NextDouble() * maxX;
                y = rnd.NextDouble() * maxY;

                var cx = x + size / 2;
                var cy = y + size / 2;
                var r = size / 2;
                var ok = true;

                foreach (var p in placed)
                {
                    var dx = cx - p.Cx;
                    var dy = cy - p.Cy;
                    var dist = Math.Sqrt(dx * dx + dy * dy);
                    var minDist = r + p.R + 60;
                    if (dist < minDist) { ok = false; break; }
                }

                if (ok || attempt == 39)
                {
                    set(x, y);
                    placed.Add((cx, cy, r));
                    break;
                }
            }
        }
    }

    partial void OnCurrentBoardChanged(Board? value)
    {
        OnPropertyChanged(nameof(HasBoard));
        OnPropertyChanged(nameof(IsBoardOpen));
    }

}
