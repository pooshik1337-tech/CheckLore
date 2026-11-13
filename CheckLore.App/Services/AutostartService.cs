using System;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace CheckLore.App.Services;

[SupportedOSPlatform("windows")]
public static class AutostartService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppName = "CheckLore";

    public static void Apply(string mode)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true)
                            ?? Registry.CurrentUser.CreateSubKey(RunKey);
            if (key == null) return;

            var enable = string.Equals(mode, "yes", StringComparison.OrdinalIgnoreCase)
                      || string.Equals(mode, "minimized", StringComparison.OrdinalIgnoreCase);
            if (!enable)
            {
                key.DeleteValue(AppName, throwOnMissingValue: false);
                return;
            }

            var exe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exe)) return;
            var args = string.Equals(mode, "minimized", StringComparison.OrdinalIgnoreCase) ? " --minimized" : "";
            key.SetValue(AppName, $"\"{exe}\"{args}");
        }
        catch
        {
            // недоступен реестр/права — молча пропускаем
        }
    }
}
