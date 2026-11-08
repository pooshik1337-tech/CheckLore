using System.Text.Json.Serialization;

namespace CheckLore.Core.Models;

/// <summary>
/// Файл тома в папке tomes. Формат совпадает с Electron:
/// { "title": "...", "content": "...", "tomeType": "markdown" }.
/// </summary>
public sealed class Tome
{
    [JsonPropertyName("title")]    public string Title { get; set; } = "";
    [JsonPropertyName("content")]  public string Content { get; set; } = "";
    [JsonPropertyName("tomeType")] public string TomeType { get; set; } = "markdown";
}
