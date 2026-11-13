using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using MsBox.Avalonia;
using MsBox.Avalonia.Dto;
using MsBox.Avalonia.Models;

namespace CheckLore.App.Services;

/// <summary>
/// Единые окна подтверждения CheckLore: без системной рамки, с русскими кнопками
/// и фоном текущей темы. MessageBox.Avalonia используется как движок окна.
/// </summary>
public static class MessageBoxHelper
{
    public static async Task<bool> ConfirmAsync(Window owner, string title, string message)
    {
        var yes = Loc.T("btn_yes");
        var no = Loc.T("btn_no");
        var box = MessageBoxManager.GetMessageBoxCustom(new MessageBoxCustomParams
        {
            ContentTitle = title,
            ContentMessage = message,
            ButtonDefinitions = new[]
            {
                new ButtonDefinition { Name = yes, IsDefault = true },
                new ButtonDefinition { Name = no, IsCancel = true },
            },
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            WindowDecorations = WindowDecorations.BorderOnly,
            Background = ResolveBrush("AppPanel"),
        });

        return await box.ShowWindowDialogAsync(owner) == yes;
    }

    public static async Task InfoAsync(Window owner, string title, string message)
    {
        var box = MessageBoxManager.GetMessageBoxCustom(new MessageBoxCustomParams
        {
            ContentTitle = title,
            ContentMessage = message,
            ButtonDefinitions = new[]
            {
                new ButtonDefinition { Name = Loc.T("btn_ok"), IsDefault = true, IsCancel = true },
            },
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            WindowDecorations = WindowDecorations.BorderOnly,
            Background = ResolveBrush("AppPanel"),
        });

        await box.ShowWindowDialogAsync(owner);
    }

    private static IBrush? ResolveBrush(string key)
        => Application.Current?.TryFindResource(key, out var value) == true
            ? value as IBrush
            : null;
}
