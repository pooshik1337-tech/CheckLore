using System.Text.Json;
using CheckLore.Core.Models;

namespace CheckLore.Core.Services;

public sealed class StateService
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };
    private readonly WorkspaceService _ws;

    public StateService(WorkspaceService ws) => _ws = ws;

    public AppState Load()
    {
        try
        {
            if (!File.Exists(_ws.StateFile)) return new AppState();
            return JsonSerializer.Deserialize<AppState>(File.ReadAllText(_ws.StateFile), JsonOpts) ?? new AppState();
        }
        catch { return new AppState(); }
    }

    public void Save(AppState s)
    {
        AtomicFile.WriteAllText(_ws.StateFile, JsonSerializer.Serialize(s, JsonOpts));
    }

    public void Patch(Action<AppState> mutate)
    {
        var s = Load();
        mutate(s);
        Save(s);
    }
}
