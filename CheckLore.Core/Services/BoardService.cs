using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;
using CheckLore.Core.Models;

namespace CheckLore.Core.Services;

public sealed class BoardService
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly WorkspaceService _ws;
    private readonly StateService _state;

    public BoardService(WorkspaceService ws, StateService state)
    {
        _ws = ws;
        _state = state;
    }

    public sealed record BoardListItem(string Id, string Name, long UpdatedAt, int ItemsCount);

    public List<BoardListItem> List()
    {
        if (!Directory.Exists(_ws.BoardsDir)) return new();
        var result = new List<BoardListItem>();
        foreach (var file in Directory.GetFiles(_ws.BoardsDir, "board-*.json"))
        {
            try
            {
                var id = Path.GetFileNameWithoutExtension(file)["board-".Length..];
                var stat = new FileInfo(file);
                var data = JsonSerializer.Deserialize<Board>(File.ReadAllText(file), JsonOpts);
                result.Add(new BoardListItem(
                    id,
                    data?.Name ?? "Без названия",
                    stat.LastWriteTimeUtc.Ticks,
                    data?.Items?.Count ?? 0));
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[BoardService.List] {file}: {ex.Message}");
            }
        }
        return result.OrderByDescending(b => b.UpdatedAt).ToList();
    }

    public Board? Load(string id)
    {
        var path = _ws.BoardPath(id);
        if (!File.Exists(path)) return null;
        try
        {
            var board = JsonSerializer.Deserialize<Board>(File.ReadAllText(path), JsonOpts);
            board?.Normalize();
            return board;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[BoardService.Load] {id}: {ex}");
            return null;
        }
    }

    private static string NewId() =>
        "b" + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString("x")
            + Guid.NewGuid().ToString("N")[..4];

    public (string Id, Board Board) Create(string name, string? template)
    {
        var id = NewId();
        var board = BoardTemplates.Create(name, template);
        Save(id, board);
        _state.Patch(s => s.LastBoardId = id);
        return (id, board);
    }

    public bool Save(string id, Board board)
    {
        try
        {
            Directory.CreateDirectory(_ws.BoardsDir);
            var path = _ws.BoardPath(id);
            Backup(id, path);
            board.Normalize();
            AtomicFile.WriteAllText(path, JsonSerializer.Serialize(board, JsonOpts));
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[BoardService.Save] {id}: {ex}");
            return false;
        }
    }

    private void Backup(string id, string sourcePath)
    {
        try
        {
            if (!File.Exists(sourcePath)) return;

            var backupsDir = Path.Combine(_ws.BoardsDir, "backups");
            Directory.CreateDirectory(backupsDir);

            var stamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH-mm-ss-fff");
            var dest = Path.Combine(backupsDir, $"board-{id}-{stamp}.json");
            File.Copy(sourcePath, dest);

            var olds = Directory.GetFiles(backupsDir, $"board-{id}-*.json")
                                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                                .ToList();
            while (olds.Count > 10)
            {
                try { File.Delete(olds[0]); } catch { }
                olds.RemoveAt(0);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[BoardService.Backup] {id}: {ex.Message}");
        }
    }

    public bool Delete(string id)
    {
        var path = _ws.BoardPath(id);
        if (File.Exists(path)) File.Delete(path);
        _state.Patch(s =>
        {
            if (s.LastBoardId == id) s.LastBoardId = null;
        });
        return true;
    }

    public bool Rename(string id, string newName)
    {
        var board = Load(id);
        if (board is null) return false;
        board.Name = newName;
        return Save(id, board);
    }

    public void SetLastBoard(string id) => _state.Patch(s => s.LastBoardId = id);

    public bool Export(string id, string destinationPath)
    {
        var board = Load(id);
        if (board is null) return false;
        try
        {
            var ext = Path.GetExtension(destinationPath).ToLowerInvariant();
            if (ext is ".json")
            {
                AtomicFile.WriteAllText(destinationPath, JsonSerializer.Serialize(board, JsonOpts));
                return true;
            }

            // Bundle export: board.json + referenced images
            if (File.Exists(destinationPath)) File.Delete(destinationPath);
            using var zip = ZipFile.Open(destinationPath, ZipArchiveMode.Create);
            var exportBoard = JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(board, JsonOpts), JsonOpts) ?? board;
            exportBoard.Normalize();

            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in exportBoard.Items)
            {
                var src = item.Src;
                if (string.IsNullOrWhiteSpace(src)) continue;
                var resolved = ResolveImagePath(src);
                if (resolved == null || !File.Exists(resolved)) continue;

                var name = Path.GetFileName(resolved);
                if (string.IsNullOrWhiteSpace(name)) name = "image.png";
                var baseName = Path.GetFileNameWithoutExtension(name);
                var extn = Path.GetExtension(name);
                var finalName = name;
                var n = 1;
                while (!usedNames.Add(finalName))
                    finalName = $"{baseName}_{n++}{extn}";

                zip.CreateEntryFromFile(resolved, "images/" + finalName, CompressionLevel.Optimal);
                item.Src = "images/" + finalName;
            }

            var entry = zip.CreateEntry("board.json", CompressionLevel.Optimal);
            using (var stream = entry.Open())
            using (var writer = new StreamWriter(stream))
            {
                writer.Write(JsonSerializer.Serialize(exportBoard, JsonOpts));
            }

            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[BoardService.Export] {id}: {ex}");
            return false;
        }
    }

    public (string Id, Board Board)? Import(string sourcePath, string? nameOverride = null)
    {
        try
        {
            Board? board = null;
            var ext = Path.GetExtension(sourcePath).ToLowerInvariant();

            if (ext is ".zip" or ".checklore")
            {
                using var zip = ZipFile.OpenRead(sourcePath);
                var boardEntry = zip.GetEntry("board.json") ?? zip.Entries.FirstOrDefault(e => e.FullName.EndsWith(".json", StringComparison.OrdinalIgnoreCase));
                if (boardEntry == null) return null;
                using (var s = boardEntry.Open())
                using (var r = new StreamReader(s))
                {
                    board = JsonSerializer.Deserialize<Board>(r.ReadToEnd(), JsonOpts);
                }
                if (board is null || board.Items is null) return null;
                board.Normalize();

                Directory.CreateDirectory(_ws.ImagesDir);
                foreach (var item in board.Items)
                {
                    var src = item.Src;
                    if (string.IsNullOrWhiteSpace(src)) continue;
                    var normalized = src.Replace('\\', '/').TrimStart('/');
                    var imgEntry = zip.GetEntry(normalized)
                                   ?? zip.Entries.FirstOrDefault(e => string.Equals(e.FullName.Replace('\\', '/'), normalized, StringComparison.OrdinalIgnoreCase))
                                   ?? zip.Entries.FirstOrDefault(e => string.Equals(Path.GetFileName(e.FullName), Path.GetFileName(normalized), StringComparison.OrdinalIgnoreCase));
                    if (imgEntry == null) continue;

                    var name = $"img-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds():x}-{Guid.NewGuid().ToString("N")[..6]}{Path.GetExtension(imgEntry.Name)}";
                    var dest = Path.Combine(_ws.ImagesDir, name);
                    using (var es = imgEntry.Open())
                    using (var fs = File.Create(dest))
                    {
                        es.CopyTo(fs);
                    }
                    item.Src = dest;
                }
            }
            else
            {
                board = JsonSerializer.Deserialize<Board>(File.ReadAllText(sourcePath), JsonOpts);
                if (board is null || board.Items is null) return null;
                board.Normalize();

                // If JSON was exported with sibling images/ folder, import them.
                var baseDir = Path.GetDirectoryName(sourcePath);
                if (!string.IsNullOrWhiteSpace(baseDir))
                {
                    Directory.CreateDirectory(_ws.ImagesDir);
                    foreach (var item in board.Items)
                    {
                        var src = item.Src;
                        if (string.IsNullOrWhiteSpace(src)) continue;
                        var resolved = ResolveImagePath(src);
                        if (resolved != null && File.Exists(resolved)) continue;
                        var candidate = Path.Combine(baseDir, src.Replace('/', Path.DirectorySeparatorChar));
                        if (!File.Exists(candidate)) continue;
                        var name = $"img-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds():x}-{Guid.NewGuid().ToString("N")[..6]}{Path.GetExtension(candidate)}";
                        var dest = Path.Combine(_ws.ImagesDir, name);
                        File.Copy(candidate, dest, false);
                        item.Src = dest;
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(nameOverride))
                board.Name = nameOverride.Trim();

            var id = NewId();
            Save(id, board);
            return (id, board);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[BoardService.Import] {sourcePath}: {ex}");
            return null;
        }
    }

    private string? ResolveImagePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        if (File.Exists(path)) return path;
        var candidate = Path.Combine(_ws.WorkspacePath, path);
        if (File.Exists(candidate)) return candidate;
        var imagesCandidate = Path.Combine(_ws.ImagesDir, Path.GetFileName(path));
        if (File.Exists(imagesCandidate)) return imagesCandidate;
        return null;
    }
}
