using System.Text.Json.Serialization;

namespace CheckLore.Core.Models;

public sealed class Board
{
    [JsonPropertyName("name")] public string Name { get; set; } = "Новая доска";
    [JsonPropertyName("width")] public double Width { get; set; } = 2500;
    [JsonPropertyName("height")] public double Height { get; set; } = 2500;
    [JsonPropertyName("items")] public List<CardItem> Items { get; set; } = new();
    [JsonPropertyName("links")] public List<CardLink> Links { get; set; } = new();
    [JsonPropertyName("statuses")] public List<StatusDefinition> Statuses { get; set; } = new();

    /// <summary>
    /// Приводит список к рабочему виду после чтения чужого JSON:
    /// в Electron некоторые поля могли быть null.
    /// </summary>
    public void Normalize()
    {
        Items ??= new();
        Links ??= new();
        Statuses ??= new();
        Items.RemoveAll(i => i is null);

        // Миграция: "область" (frame) -> "папка" (folder) с явным хранением содержимого.
        var folders = Items.Where(i => i.Type == "frame" || i.Type == "folder").ToList();
        foreach (var f in folders)
        {
            if (f.Type == "frame") f.Type = "folder";
        }
        if (folders.Count == 0) return;

        static double Fh(CardItem f) => f.H > 28 ? f.H : 120;
        static double Area(CardItem f) => Math.Max(1, f.W) * Math.Max(1, Fh(f));
        static bool Inside(CardItem item, CardItem f)
        {
            var fh = Fh(f);
            return item.X < f.X + f.W && item.X + item.W > f.X &&
                   item.Y < f.Y + fh && item.Y + item.H > f.Y;
        }

        foreach (var item in Items)
        {
            if (item.Type == "folder" || item.Type == "frame") continue;
            if (!string.IsNullOrWhiteSpace(item.FolderId)) continue;
            CardItem? owner = null;
            double best = double.MaxValue;
            foreach (var f in folders)
            {
                if (!Inside(item, f)) continue;
                var a = Area(f);
                if (a < best) { best = a; owner = f; }
            }
            if (owner != null) item.FolderId = owner.Id;
        }
    }

    public Board Clone() => new()
    {
        Name = Name,
        Width = Width,
        Height = Height,
        Items = Items.Select(i => System.Text.Json.JsonSerializer.Deserialize<CardItem>(
            System.Text.Json.JsonSerializer.Serialize(i))!).ToList(),
        Links = Links.ToList(),
        Statuses = Statuses.ToList(),
    };
}
