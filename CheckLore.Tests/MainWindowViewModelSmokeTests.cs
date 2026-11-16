using CheckLore.App.Services;
using CheckLore.App.ViewModels;
using CheckLore.Core.Services;
using CheckLore.Tests.Infrastructure;
using FluentAssertions;

namespace CheckLore.Tests;

public class MainWindowViewModelSmokeTests
{
    private static MainWindowViewModel CreateVm(TempWorkspace temp)
    {
        var settingsService = new SettingsService(temp.Workspace);
        var stateService = new StateService(temp.Workspace);
        var boardService = new BoardService(temp.Workspace, stateService);
        var tomeService = new TomeService(temp.Workspace);
        var imageService = new ImageService(temp.Workspace);

        var prevLang = Loc.CurrentLanguage;
        try
        {
            Loc.SetLanguage("ru");
            return new MainWindowViewModel(
                temp.Workspace, settingsService, stateService, boardService, tomeService, imageService);
        }
        finally
        {
            Loc.SetLanguage(prevLang);
        }
    }

    [Fact]
    public void Create_board_changes_state_without_exception()
    {
        using var temp = new TempWorkspace();
        var vm = CreateVm(temp);

        Action act = () => vm.CreateAndOpenBoard("Smoke board", null);

        act.Should().NotThrow();
        vm.CurrentBoardId.Should().NotBeNullOrEmpty();
        vm.CurrentBoard.Should().NotBeNull();
        vm.IsWelcomeVisible.Should().BeFalse();
        vm.HasBoard.Should().BeTrue();
    }

    [Fact]
    public void Save_current_board_persists_board_file()
    {
        using var temp = new TempWorkspace();
        var vm = CreateVm(temp);
        vm.CreateAndOpenBoard("Smoke board", null);

        var ok = vm.SaveCurrentBoard(showStatus: false);
        var boardPath = temp.Workspace.BoardPath(vm.CurrentBoardId!);

        ok.Should().BeTrue();
        File.Exists(boardPath).Should().BeTrue();
    }
}
