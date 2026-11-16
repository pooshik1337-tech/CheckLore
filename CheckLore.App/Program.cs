using Avalonia;
using Fluid.Avalonia.Acrylic;
using Serilog;
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace CheckLore.App;

internal sealed class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        ConfigureLogging();

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            var ex = e.ExceptionObject as Exception;
            Log.Fatal(ex, "Unhandled domain exception. IsTerminating={IsTerminating}", e.IsTerminating);
            ReportCrash(ex);
        };

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.Error(e.Exception, "Unobserved task exception");
            e.SetObserved();
        };

        try
        {
            Log.Information("CheckLore starting. Args={Args}", args);
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Fatal startup/runtime exception");
            ReportCrash(ex);
            throw;
        }
        finally
        {
            Log.Information("CheckLore exiting");
            Log.CloseAndFlush();
        }
    }

    /// <summary>
    /// Логи пишем в %APPDATA%\CheckLore\CheckLoreWorkspace\logs\app.log
    /// (та же рабочая папка, что и у Electron-версии), с ежедневной ротацией.
    /// </summary>
    private static void ConfigureLogging()
    {
        try
        {
            var logDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "CheckLore", "CheckLoreWorkspace", "logs");
            Directory.CreateDirectory(logDir);

            var logPath = Path.Combine(logDir, "app.log");

            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Debug()
                .Enrich.FromLogContext()
                .WriteTo.File(
                    logPath,
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 14,
                    outputTemplate:
                        "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Message:lj}{NewLine}{Exception}")
                .CreateLogger();

            AppDomain.CurrentDomain.ProcessExit += (_, _) => Log.CloseAndFlush();
        }
        catch
        {
            // Если лог создать не удалось, приложение всё равно должно запуститься.
            Log.Logger = new LoggerConfiguration().CreateLogger();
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
