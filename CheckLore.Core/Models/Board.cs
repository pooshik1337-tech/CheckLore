using System.Text.Json.Serialization;

namespace CheckLore.Core.Models;

public sealed class Board
{
    [JsonPropertyName("name")]     public string Name { get; set; } = "Новая доска";
    [JsonPropertyName("width")]    public double Width { get; set; } = 2500;
    [JsonPropertyName("height")]   public double Height { get; set; } = 2500;
    [JsonPropertyName("items")]    public List<CardItem> Items { get; set; } = new();
    [JsonPropertyName("links")]    public List<CardLink> Links { get; set; } = new();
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
    }

    public Board Clone() => new()
    {
        Name = Name, Width = Width, Height = Height,
        Items = Items.Select(i => System.Text.Json.JsonSerializer.Deserialize<CardItem>(
            System.Text.Json.JsonSerializer.Serialize(i))!).ToList(),
        Links = Links.ToList(),
        Statuses = Statuses.ToList(),
    };
}
