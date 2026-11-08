using System.Text.Json;

namespace CheckLore.Core.Services;

public sealed class WorkspaceService
{
    public string WorkspacePath { get; }
    public string BoardsDir { get; }
    public string TomesDir { get; }
    public string BackupsDir { get; }
    public string ImagesDir { get; }
    public string SettingsFile { get; }
    public string StateFile { get; }

    public WorkspaceService() : this(null) { }

    /// <summary>
    /// workspacePath можно передать явно — это пригодится для портативной
    /// версии и для проверок совместимости.
    /// </summary>
    public WorkspaceService(string? workspacePath)
    {
        WorkspacePath = string.IsNullOrWhiteSpace(workspacePath)
            ? ResolveWorkspacePath()
            : Path.GetFullPath(workspacePath);
        BoardsDir     = Path.Combine(WorkspacePath, "boards");
        TomesDir      = Path.Combine(WorkspacePath, "tomes");
        BackupsDir    = Path.Combine(TomesDir, "backups");
        ImagesDir     = Path.Combine(WorkspacePath, "images");
        SettingsFile  = Path.Combine(WorkspacePath, "settings.json");
        StateFile     = Path.Combine(WorkspacePath, "state.json");
    }

    /// <summary>
    /// Electron хранит данные в %APPDATA%\CheckLore\CheckLoreWorkspace
    /// (app.getPath('userData') + 'CheckLoreWorkspace'). Именно эту папку
    /// используем, чтобы доски и тома открывались в обеих версиях.
    /// Старую папку %APPDATA%\CheckLoreWorkspace подхватываем один раз.
    /// </summary>
    private static string ResolveWorkspacePath()
    {
        var appData = Environment.GetFolderPath(
            Environment.SpecialFolder.ApplicationData,
            Environment.SpecialFolderOption.Create);

        var electron = Path.Combine(appData, "CheckLore", "CheckLoreWorkspace");
        var legacy   = Path.Combine(appData, "CheckLoreWorkspace");

        if (HasData(electron)) return electron;

        if (HasData(legacy))
        {
            TryCopyDirectory(legacy, electron);
            return electron;
        }

        return electron;
    }

    private static bool HasData(string dir)
    {
        if (File.Exists(Path.Combine(dir, "settings.json"))) return true;
        foreach (var sub in new[] { "boards", "tomes" })
        {
            var p = Path.Combine(dir, sub);
            if (Directory.Exists(p) && Directory.EnumerateFiles(p).Any()) return true;
        }
        return false;
    }

    private static void TryCopyDirectory(string source, string target)
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(source, file);
                var dest = Path.Combine(target, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                if (!File.Exists(dest)) File.Copy(file, dest);
            }
        }
        catch
        {
            // миграция не должна мешать запуску
        }
    }

    public void Ensure()
    {
        foreach (var d in new[] { WorkspacePath, BoardsDir, TomesDir, BackupsDir, ImagesDir })
            Directory.CreateDirectory(d);

        if (!File.Exists(SettingsFile))
            AtomicFile.WriteAllText(SettingsFile, JsonSerializer.Serialize(new Models.AppSettings(), JsonOpts));

        if (!File.Exists(StateFile))
            AtomicFile.WriteAllText(StateFile, "{}");

        MigrateLegacyBoard();
    }

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private void MigrateLegacyBoard()
    {
        var legacy = Path.Combine(WorkspacePath, "board.json");
        if (!File.Exists(legacy)) return;

        try
        {
            var hasBoards = Directory.Exists(BoardsDir) &&
                            Directory.GetFiles(BoardsDir, "board-*.json").Length > 0;
            if (hasBoards) return;

            var dest = Path.Combine(BoardsDir, "board-legacy.json");
            File.Copy(legacy, dest, overwrite: false);

            if (!File.Exists(StateFile) || new FileInfo(StateFile).Length < 4)
                AtomicFile.WriteAllText(StateFile, JsonSerializer.Serialize(new { lastBoardId = "legacy" }, JsonOpts));
        }
        catch
        {
            // миграция не должна мешать запуску
        }
    }

    public string BoardPath(string id) => Path.Combine(BoardsDir, $"board-{id}.json");
    public string TomePath(string id)  => Path.Combine(TomesDir, $"tome-{id}.json");

    public static string ToFileUrl(string path)
    {
        var s = path.Replace('\\', '/');
        if (!s.StartsWith('/')) s = "/" + s;
        return "file://" + s;
    }
}
