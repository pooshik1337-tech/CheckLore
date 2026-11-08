using System.Threading.Tasks;
using Avalonia.Controls;
using MsBox.Avalonia;
using MsBox.Avalonia.Dto;
using MsBox.Avalonia.Enums;

namespace CheckLore.App.Services;

public static class MessageBoxHelper
{
    public static Task<ButtonResult> ConfirmAsync(Window owner, string title, string message)
        => MessageBoxManager.GetMessageBoxStandard(new MessageBoxStandardParams
        {
            ContentTitle = title,
            ContentMessage = message,
            ButtonDefinitions = ButtonEnum.YesNo,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            WindowDecorations = Avalonia.Controls.WindowDecorations.BorderOnly,
        }).ShowWindowDialogAsync(owner);

    public static Task<ButtonResult> InfoAsync(Window owner, string title, string message)
        => MessageBoxManager.GetMessageBoxStandard(new MessageBoxStandardParams
        {
            ContentTitle = title,
            ContentMessage = message,
            ButtonDefinitions = ButtonEnum.Ok,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            WindowDecorations = Avalonia.Controls.WindowDecorations.BorderOnly,
        }).ShowWindowDialogAsync(owner);
}
