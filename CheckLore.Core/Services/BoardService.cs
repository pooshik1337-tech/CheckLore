using System.Diagnostics;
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
            AtomicFile.WriteAllText(destinationPath, JsonSerializer.Serialize(board, JsonOpts));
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
            var board = JsonSerializer.Deserialize<Board>(File.ReadAllText(sourcePath), JsonOpts);
            if (board is null || board.Items is null) return null;
            board.Normalize();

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
}
