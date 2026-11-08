using System.Text.Json;
using CheckLore.Core.Models;
using CheckLore.Core.Services;

var failures = new List<string>();
var passes = 0;

void Check(string name, bool ok, string? details = null)
{
    if (ok) { passes++; Console.WriteLine($"PASS  {name}"); }
    else { failures.Add(name + (details is null ? "" : $" — {details}")); Console.WriteLine($"FAIL  {name}  {details}"); }
}

var temp = Path.Combine(Path.GetTempPath(), "checklore-compat-" + Guid.NewGuid().ToString("N")[..8]);
var ws = new WorkspaceService(temp);
ws.Ensure();

var state = new StateService(ws);
var boards = new BoardService(ws, state);
var tomes = new TomeService(ws);

Console.WriteLine($"Workspace: {ws.WorkspacePath}");
Console.WriteLine();

// 1. Electron reference board: load, save, import.
var reference = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
    "CheckLore", "CheckLoreWorkspace", "boards", "board-ref.json");

if (File.Exists(reference))
{
    var raw = File.ReadAllText(reference);
    var src = JsonSerializer.Deserialize<Board>(raw) ?? new Board();
    src.Normalize();

    File.Copy(reference, ws.BoardPath("ref"), overwrite: true);
    var loaded = boards.Load("ref");
    Check("Electron board loads", loaded is not null);
    Check("Electron items preserved", loaded?.Items.Count == src.Items.Count,
        $"{loaded?.Items.Count} != {src.Items.Count}");
    Check("Electron statuses preserved", loaded?.Statuses.Count == src.Statuses.Count,
        $"{loaded?.Statuses.Count} != {src.Statuses.Count}");
    Check("Electron links preserved", loaded?.Links.Count == src.Links.Count,
        $"{loaded?.Links.Count} != {src.Links.Count}");

    Check("Electron board saves", boards.Save("ref-saved", loaded!));
    var savedRaw = File.ReadAllText(ws.BoardPath("ref-saved"));
    using (var doc = JsonDocument.Parse(savedRaw))
    {
        var root = doc.RootElement;
        Check("Saved JSON has items", root.TryGetProperty("items", out var items) && items.GetArrayLength() == src.Items.Count);
        Check("Saved JSON has links", root.TryGetProperty("links", out _));
        Check("Saved JSON has statuses", root.TryGetProperty("statuses", out var st) && st.GetArrayLength() == src.Statuses.Count);
    }

    var imported = boards.Import(reference, "Импорт из Electron");
    Check("Import returns board", imported is not null);
    Check("Import keeps statuses", imported?.Board.Statuses.Count == src.Statuses.Count,
        $"{imported?.Board.Statuses.Count} != {src.Statuses.Count}");
    Check("Import keeps links", imported?.Board.Links.Count == src.Links.Count,
        $"{imported?.Board.Links.Count} != {src.Links.Count}");
}
else
{
    Console.WriteLine($"SKIP  reference board not found: {reference}");
}

// 2. All templates.
string[] templates =
{
    "writer", "smm", "artist", "gamedev", "student", "crypto", "event", "hr",
    "renovation", "recipe", "dnd", "music", "travel", "fitness", "goals", "startup",
};

foreach (var tpl in templates)
{
    var (id, board) = boards.Create("Тест " + tpl, tpl);
    Check($"template {tpl}: has items", board.Items.Count > 0, $"{board.Items.Count}");
    Check($"template {tpl}: has statuses", board.Statuses.Count >= 3, $"{board.Statuses.Count}");
    Check($"template {tpl}: saved", File.Exists(ws.BoardPath(id)));
}

// Aliases must not fall back to default.
foreach (var tpl in new[] { "marketing", "photo", "science", "finance", "wedding", "world", "video" })
{
    var (_, board) = boards.Create("Alias " + tpl, tpl);
    Check($"alias {tpl}: has statuses", board.Statuses.Count >= 3, $"{board.Statuses.Count}");
}

// 3. Tome type preservation (Electron bug fix).
var tomePath = tomes.Create("t1", "Тестовый том", "# Заголовок", "markdown");
Check("Tome created", File.Exists(tomePath));
Check("Tome write", tomes.Write(tomePath, "Новое имя", "Новый текст"));
var tome = tomes.Read(tomePath);
Check("Tome content written", tome?.Content == "Новый текст", tome?.Content);
Check("Tome type preserved after write", tome?.TomeType == "markdown", tome?.TomeType);
Check("Tome rename", tomes.RenameFile(tomePath, "Ещё имя"));
Check("Tome type preserved after rename", tomes.Read(tomePath)?.TomeType == "markdown");

// 4. Settings round-trip with new board autosave.
var settingsService = new SettingsService(ws);
var settings = settingsService.Load();
Check("Default theme is dark", settings.Theme == "dark", settings.Theme);
settings.BoardAutosaveSeconds = 7;
settingsService.Save(settings);
var reloaded = settingsService.Load();
Check("Board autosave setting saved", reloaded.BoardAutosaveSeconds == 7, reloaded.BoardAutosaveSeconds.ToString());

// 5. Board file format stays Electron-compatible.
var sample = boards.Load("ref") ?? BoardTemplates.Create("Проверка", "writer");
var samplePath = ws.BoardPath("format");
boards.Save("format", sample);
using (var doc = JsonDocument.Parse(File.ReadAllText(samplePath)))
{
    var root = doc.RootElement;
    Check("Board has name", root.TryGetProperty("name", out _));
    Check("Board has width/height", root.TryGetProperty("width", out _) && root.TryGetProperty("height", out _));
    Check("Board has items/links/statuses",
        root.TryGetProperty("items", out _) &&
        root.TryGetProperty("links", out _) &&
        root.TryGetProperty("statuses", out _));
}

// Cleanup.
try { Directory.Delete(temp, recursive: true); } catch { }

Console.WriteLine();
Console.WriteLine($"Итого: {passes} успешно, {failures.Count} ошибок.");
if (failures.Count > 0)
{
    foreach (var f in failures) Console.WriteLine("  - " + f);
    Environment.Exit(1);
}
