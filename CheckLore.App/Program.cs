using Avalonia;
using Fluid.Avalonia.Acrylic;
using System;
using System.IO;
using System.Runtime.InteropServices;

namespace CheckLore.App;

internal sealed class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            ReportCrash(e.ExceptionObject as Exception);

        try
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        catch (Exception ex)
        {
            ReportCrash(ex);
            throw;
        }
    }

    private static void ReportCrash(Exception? ex)
    {
        var logPath = Path.Combine(AppContext.BaseDirectory, "startup-error.log");
        try
        {
            File.WriteAllText(logPath, DateTime.Now + Environment.NewLine + ex);
        }
        catch { }

        try
        {
            MessageBoxW(IntPtr.Zero,
                "CheckLore не смог запуститься. / CheckLore failed to start." + Environment.NewLine + Environment.NewLine +
                (ex?.Message ?? "Неизвестная ошибка / Unknown error") + Environment.NewLine + Environment.NewLine +
                "Подробности / Details: " + logPath,
                "CheckLore — ошибка запуска / startup error",
                0x00000010); // MB_ICONERROR | MB_OK
        }
        catch { }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .UseAcrylicPerformanceDefaults()
            .LogToTrace();
}
