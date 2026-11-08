namespace CheckLore.Core.Services;

public sealed class ImageService
{
    private static readonly string[] AllowedExtensions =
    {
        ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".tif", ".tiff", ".ico", ".svg",
    };

    private readonly WorkspaceService _ws;

    public ImageService(WorkspaceService ws) => _ws = ws;

    public static bool IsSupported(string path) =>
        AllowedExtensions.Contains(Path.GetExtension(path).ToLowerInvariant());

    /// <summary>
    /// Копирует выбранный файл в рабочее пространство и возвращает полный путь копии.
    /// </summary>
    public string? Import(string sourcePath)
    {
        try
        {
            if (!File.Exists(sourcePath) || !IsSupported(sourcePath)) return null;
            Directory.CreateDirectory(_ws.ImagesDir);

            var ext = Path.GetExtension(sourcePath).ToLowerInvariant();
            var name = $"img-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds():x}"
                       + $"-{Guid.NewGuid().ToString("N")[..6]}{ext}";
            var dest = Path.Combine(_ws.ImagesDir, name);
            File.Copy(sourcePath, dest, overwrite: false);
            return dest;
        }
        catch { return null; }
    }

    /// <summary>
    /// Возвращает путь к картинке, если он существует. Поддерживает старые
    /// относительные пути (например, images/foo.png).
    /// </summary>
    public string? Resolve(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        if (File.Exists(path)) return path;

        var candidate = Path.Combine(_ws.WorkspacePath, path);
        return File.Exists(candidate) ? candidate : null;
    }

    public bool Delete(string? path)
    {
        try
        {
            var resolved = Resolve(path);
            if (resolved is null) return false;
            File.Delete(resolved);
            return true;
        }
        catch { return false; }
    }
}
