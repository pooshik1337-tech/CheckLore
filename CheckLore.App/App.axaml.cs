using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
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
            ThemeService.Apply(settings.Theme);

            var vm = new MainWindowViewModel(
                workspace, settingsService, stateService, boardService, tomeService, imageService);

            var window = new MainWindow { DataContext = vm };
            desktop.MainWindow = window;
            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;
            window.Show();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
