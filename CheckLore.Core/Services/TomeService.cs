using System.Text.Json;
using System.Text.RegularExpressions;

namespace CheckLore.Core.Services;

public sealed class TomeService
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly WorkspaceService _ws;

    public TomeService(WorkspaceService ws) => _ws = ws;

    public sealed record TomeListItem(
        string FilePath, string FileName, string Title,
        string Preview, long Size, long UpdatedAt, int Chars,
        List<(string Id, string Name)> LinkedBoards);

    private static bool IsInside(string dir, string path)
    {
        var full = Path.GetFullPath(path);
        var fullDir = Path.GetFullPath(dir);
        return full.StartsWith(fullDir, StringComparison.OrdinalIgnoreCase);
    }

    public string Create(string id, string title, string content, string tomeType = "markdown")
    {
        var file = _ws.TomePath(id);
        Directory.CreateDirectory(_ws.TomesDir);
        AtomicFile.WriteAllText(file, JsonSerializer.Serialize(
            new Models.Tome { Title = title, Content = content, TomeType = tomeType }, JsonOpts));
        return file;
    }

    public Models.Tome? Read(string filePath)
    {
        if (!IsInside(_ws.TomesDir, filePath) || !File.Exists(filePath)) return null;
        try { return JsonSerializer.Deserialize<Models.Tome>(File.ReadAllText(filePath), JsonOpts); }
        catch { return null; }
    }

    public bool Write(string filePath, string title, string content, string? tomeType = null)
    {
        if (!IsInside(_ws.TomesDir, filePath)) throw new UnauthorizedAccessException("forbidden path");
        try
        {
            Models.Tome prev;
            try { prev = JsonSerializer.Deserialize<Models.Tome>(File.ReadAllText(filePath), JsonOpts) ?? new(); }
            catch { prev = new(); }
            prev.Title = title;
            prev.Content = content;
            if (!string.IsNullOrWhiteSpace(tomeType))
                prev.TomeType = tomeType;

            AtomicFile.WriteAllText(filePath, JsonSerializer.Serialize(prev, JsonOpts));
            return true;
        }
        catch { return false; }
    }

    /// <summary>Переименование тома без потери tomeType (в Electron он терялся).</summary>
    public bool RenameFile(string filePath, string title)
    {
        if (!IsInside(_ws.TomesDir, filePath) || !File.Exists(filePath)) return false;
        try
        {
            var data = JsonSerializer.Deserialize<Models.Tome>(File.ReadAllText(filePath), JsonOpts) ?? new();
            data.Title = title;
            AtomicFile.WriteAllText(filePath, JsonSerializer.Serialize(data, JsonOpts));
            return true;
        }
        catch { return false; }
    }

    public bool Backup(string filePath)
    {
        try
        {
            if (!File.Exists(filePath)) return false;
            var name = Path.GetFileNameWithoutExtension(filePath);
            var ext  = Path.GetExtension(filePath);
            var stamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH-mm-ss-fff");
            var dest = Path.Combine(_ws.BackupsDir, $"{name}-{stamp}{ext}");
            File.Copy(filePath, dest);

            var olds = Directory.GetFiles(_ws.BackupsDir, $"{name}-*{ext}")
                                .OrderBy(f => f).ToList();
            while (olds.Count > 20)
            {
                try { File.Delete(olds[0]); } catch { }
                olds.RemoveAt(0);
            }
            return true;
        }
        catch { return false; }
    }

    public List<TomeListItem> ListAll(BoardService boards)
    {
        if (!Directory.Exists(_ws.TomesDir)) return new();
        var result = new List<TomeListItem>();
        var allBoards = boards.List();

        var linked = new Dictionary<string, List<(string Id, string Name)>>();
        foreach (var bi in allBoards)
        {
            var board = boards.Load(bi.Id);
            if (board is null) continue;
            foreach (var item in board.Items)
            {
                if (item.Type != "tome" || string.IsNullOrEmpty(item.FilePath)) continue;
                if (!linked.TryGetValue(item.FilePath, out var list))
                    linked[item.FilePath] = list = new();
                list.Add((bi.Id, board.Name));
            }
        }

        foreach (var file in Directory.GetFiles(_ws.TomesDir, "*.json"))
        {
            try
            {
                var stat = new FileInfo(file);
                var data = Read(file);
                if (data is null) continue;
                var plain = Regex.Replace(data.Content ?? "", @"<[^>]*>", " ");
                plain = Regex.Replace(plain, @"[#*`~>\-\[\]\(\)]", " ");
                plain = Regex.Replace(plain, @"&nbsp;", " ");
                plain = Regex.Replace(plain, @"\s+", " ").Trim();

                result.Add(new TomeListItem(
                    file,
                    Path.GetFileName(file),
                    string.IsNullOrWhiteSpace(data.Title) ? "Без названия" : data.Title,
                    plain.Length > 160 ? plain[..160] : plain,
                    stat.Length,
                    new DateTimeOffset(stat.LastWriteTimeUtc).ToUnixTimeMilliseconds(),
                    plain.Length,
                    linked.TryGetValue(file, out var lb) ? lb : new()));
            }
            catch { }
        }
        return result.OrderByDescending(t => t.UpdatedAt).ToList();
    }

    public bool DeleteFile(string filePath)
    {
        try { if (File.Exists(filePath)) File.Delete(filePath); return true; }
        catch { return false; }
    }

    /// <summary>
    /// Экспорт тома в MD/TXT/HTML. Формат определяется расширением файла.
    /// HTML-содержимое Electron-томов переносится как есть, Markdown —
    /// оборачивается в простой HTML; полноценный рендер появится в редакторе.
    /// </summary>
    public bool Export(string filePath, string destinationPath)
    {
        var data = Read(filePath);
        if (data is null) return false;

        try
        {
            var ext = Path.GetExtension(destinationPath).ToLowerInvariant();
            var content = data.Content ?? "";
            var title = string.IsNullOrWhiteSpace(data.Title) ? "Без названия" : data.Title;

            string output;
            if (ext == ".html")
            {
                output = "<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>"
                       + System.Net.WebUtility.HtmlEncode(title)
                       + "</title></head><body>" + content + "</body></html>";
            }
            else if (ext == ".txt")
            {
                output = PlainText(content);
            }
            else
            {
                output = "# " + title + "\n\n" + content;
            }

            AtomicFile.WriteAllText(destinationPath, output);
            return true;
        }
        catch { return false; }
    }

    public static string PlainText(string? markdown, int maxLength = 0)
    {
        var text = markdown ?? "";
        text = Regex.Replace(text, @"```[\s\S]*?```", " ");
        text = Regex.Replace(text, @"`([^`]*)`", "$1");
        text = Regex.Replace(text, @"!\[([^\]]*)\]\([^)]*\)", "$1");
        text = Regex.Replace(text, @"\[([^\]]*)\]\([^)]*\)", "$1");
        text = Regex.Replace(text, @"<[^>]*>", " ");
        text = Regex.Replace(text, @"^[ \t]{0,3}#{1,6}[ \t]*", "", RegexOptions.Multiline);
        text = Regex.Replace(text, @"^[ \t]{0,3}[>\-\*\+][ \t]+", "", RegexOptions.Multiline);
        text = Regex.Replace(text, @"[*_~]{1,3}", "");
        text = Regex.Replace(text, @"&nbsp;", " ");
        text = Regex.Replace(text, @"\s+", " ").Trim();

        if (maxLength > 0 && text.Length > maxLength)
            text = text[..maxLength];
        return text;
    }
}
