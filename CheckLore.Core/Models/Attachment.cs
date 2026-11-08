using System.Text.Json.Serialization;

namespace CheckLore.Core.Models;

public sealed class Attachment
{
    [JsonPropertyName("id")]    public string Id { get; set; } = "";
    [JsonPropertyName("type")]  public string Type { get; set; } = "image";
    [JsonPropertyName("src")]   public string? Src { get; set; }
    [JsonPropertyName("url")]   public string? Url { get; set; }
    [JsonPropertyName("title")] public string? Title { get; set; }
}
