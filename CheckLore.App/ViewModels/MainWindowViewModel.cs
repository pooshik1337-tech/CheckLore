using System;
using Avalonia.Threading;
using CheckLore.App.Services;
using CheckLore.Core.Models;
using CheckLore.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;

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

    [ObservableProperty] private string _currentTheme = "dark";
    [ObservableProperty] private string _language = "ru";
    [ObservableProperty] private bool _isWelcomeVisible = true;
    [ObservableProperty] private string _windowTitle = "CheckLore";
    [ObservableProperty] private string _boardInfo = "";
    [ObservableProperty] private bool _isDirty;
    [ObservableProperty] private string _statusText = "";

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
    }

    partial void OnCurrentBoardChanged(Board? value)
    {
        OnPropertyChanged(nameof(HasBoard));
        OnPropertyChanged(nameof(IsBoardOpen));
    }
}
