using System.Text.Json.Serialization;

namespace CheckLore.Core.Models;

public sealed class CardLink
{
    [JsonPropertyName("id")]   public string Id { get; set; } = "";
    [JsonPropertyName("from")] public string From { get; set; } = "";
    [JsonPropertyName("to")]   public string To { get; set; } = "";
}
