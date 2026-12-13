using System.Text.Json.Serialization;
using CheckLore.Core.Constants;

namespace CheckLore.Core.Models;

public sealed class StatusDefinition
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("label")] public string Label { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("color")] public string Color { get; set; } = StatusConstants.TodoColor;
}
