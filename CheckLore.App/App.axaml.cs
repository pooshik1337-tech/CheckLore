using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using CheckLore.App.Services;
using CheckLore.App.ViewModels;
using CheckLore.App.Views;
using CheckLore.Core.Services;

namespace CheckLore.App;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var workspace = new WorkspaceService();
            workspace.Ensure();

            var settingsService = new SettingsService(workspace);
            var stateService = new StateService(workspace);
            var boardService = new BoardService(workspace, stateService);
            var tomeService = new TomeService(workspace);
            var imageService = new ImageService(workspace);

            var settings = settingsService.Load();
            ThemeService.Apply(settings.Theme, settings.GlassOpacity);
            ThemeService.ApplyFontSize(settings.UiFontSize);
            CheckLore.App.Views.CardControl.GlowEnabled = settings.CardGlow;
            CheckLore.App.Views.CardControl.GlowGradientEnabled = settings.CardGlowGradient;
            Loc.SetLanguage(settings.Language);
            if (OperatingSystem.IsWindows())
                AutostartService.Apply(settings.AutostartMode);

            var vm = new MainWindowViewModel(
                workspace, settingsService, stateService, boardService, tomeService, imageService);

            var window = new MainWindow { DataContext = vm };
            desktop.MainWindow = window;
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            window.Show();
            SetupTray(window);

            var args = desktop.Args ?? Array.Empty<string>();
            if (Array.Exists(args, a => string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase)))
                window.HideToTrayOnStart();
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static void SetupTray(MainWindow window)
    {
        try
        {
            var menu = new NativeMenu();
            var open = new NativeMenuItem(Loc.T("tray_open"));
            open.Click += (_, _) => window.RestoreFromTray();
            var quit = new NativeMenuItem(Loc.T("tray_quit"));
            quit.Click += (_, _) => window.ExitFromTray();
            menu.Add(open);
            menu.Add(new NativeMenuItemSeparator());
            menu.Add(quit);

            Loc.LanguageChanged += () =>
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    open.Header = Loc.T("tray_open");
                    quit.Header = Loc.T("tray_quit");
                });
            };

            WindowIcon? icon = null;
            try
            {
                var uri = new Uri("avares://CheckLore.App/Assets/icon.ico");
                using var s = AssetLoader.Open(uri);
                icon = new WindowIcon(s);
            }
            catch { }

            var tray = new TrayIcon
            {
                ToolTipText = "CheckLore",
                Icon = icon,
                Menu = menu,
                IsVisible = true
            };
            tray.Clicked += (_, _) => window.RestoreFromTray();

            var icons = new TrayIcons { tray };
            TrayIcon.SetIcons(Current!, icons);
            window.TrayIconRef = tray;
        }
        catch
        {
            // трей недоступен — работаем без него
        }
    }
}
