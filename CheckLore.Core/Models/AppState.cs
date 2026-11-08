using System.Text.Json.Serialization;

namespace CheckLore.Core.Models;

public sealed class AppState
{
    [JsonPropertyName("lastBoardId")]       public string? LastBoardId { get; set; }
    [JsonPropertyName("windowState")]       public WindowBounds? WindowState { get; set; }
    [JsonPropertyName("tomeWindowState")]   public WindowBounds? TomeWindowState { get; set; }
    [JsonPropertyName("createWindowState")] public WindowBounds? CreateWindowState { get; set; }
}

public sealed class WindowBounds
{
    [JsonPropertyName("x")]         public double? X { get; set; }
    [JsonPropertyName("y")]         public double? Y { get; set; }
    [JsonPropertyName("width")]     public double Width { get; set; }
    [JsonPropertyName("height")]    public double Height { get; set; }
    [JsonPropertyName("maximized")] public bool Maximized { get; set; }
}
