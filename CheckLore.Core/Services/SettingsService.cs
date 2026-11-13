using System.Diagnostics;
using System.Text.Json;
using CheckLore.Core.Models;

namespace CheckLore.Core.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly WorkspaceService _ws;

    public SettingsService(WorkspaceService ws) => _ws = ws;

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(_ws.SettingsFile)) return new AppSettings();
            var raw = File.ReadAllText(_ws.SettingsFile);
            var s = JsonSerializer.Deserialize<AppSettings>(raw, JsonOpts) ?? new AppSettings();

            s.Ai ??= new AiSettings();
            return s;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[SettingsService.Load] {ex}");
            return new AppSettings();
        }
    }

    public void Save(AppSettings s)
    {
        AtomicFile.WriteAllText(_ws.SettingsFile, JsonSerializer.Serialize(s, JsonOpts));
    }
}
