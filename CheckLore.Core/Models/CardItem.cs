using System.Text.Json;
using System.Text.Json.Serialization;

namespace CheckLore.Core.Models;

public sealed class CardItem
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("type")] public string Type { get; set; } = "note";
    [JsonPropertyName("x")] public double X { get; set; }
    [JsonPropertyName("y")] public double Y { get; set; }
    [JsonPropertyName("w")] public double W { get; set; } = 240;
    [JsonPropertyName("h")] public double H { get; set; } = 160;

    [JsonPropertyName("title")] public string? Title { get; set; }
    [JsonPropertyName("content")] public string? Content { get; set; }
    [JsonPropertyName("tag")] public string? Tag { get; set; }
    [JsonPropertyName("author")] public string? Author { get; set; }
    [JsonPropertyName("deadline")] public string? Deadline { get; set; }
    [JsonPropertyName("status")] public string? Status { get; set; }
    [JsonPropertyName("labels")] public List<string>? Labels { get; set; }
    [JsonPropertyName("attachments")] public List<Attachment>? Attachments { get; set; }

    [JsonPropertyName("src")] public string? Src { get; set; }
    [JsonPropertyName("url")] public string? Url { get; set; }

    [JsonPropertyName("filePath")] public string? FilePath { get; set; }
    [JsonPropertyName("preview")] public string? Preview { get; set; }
    [JsonPropertyName("tomeType")] public string? TomeType { get; set; }

    [JsonPropertyName("collapsed")] public bool? Collapsed { get; set; }

    [JsonPropertyName("color")] public JsonElement? Color { get; set; }

    [JsonPropertyName("opacity")] public double? Opacity { get; set; }
    [JsonPropertyName("autoSize")] public bool? AutoSize { get; set; }
    [JsonPropertyName("hidden")] public bool? Hidden { get; set; }
    [JsonPropertyName("locked")] public bool? Locked { get; set; }
    [JsonPropertyName("pendingPlacement")] public bool? PendingPlacement { get; set; }
    [JsonPropertyName("folderId")] public string? FolderId { get; set; }
    [JsonPropertyName("frameWidthManual")] public bool? FrameWidthManual { get; set; }
    [JsonPropertyName("folderLayout")] public string? FolderLayout { get; set; }
    [JsonPropertyName("createdAt")] public long? CreatedAt { get; set; }
    [JsonPropertyName("updatedAt")] public long? UpdatedAt { get; set; }

    [JsonIgnore]
    public bool IsFrame => Type == "frame" || Type == "folder";

    [JsonIgnore]
    public bool IsFolder => Type == "frame" || Type == "folder";

    [JsonIgnore]
    public string? SimpleColorHex =>
        Color is { ValueKind: JsonValueKind.String } ? Color.Value.GetString() : null;

    [JsonIgnore]
    public FrameColor? FrameColorObj =>
        Color is { ValueKind: JsonValueKind.Object }
            ? Color.Value.Deserialize<FrameColor>()
            : null;

    public void SetSimpleColor(string? hex)
    {
        Color = hex is null ? null : JsonSerializer.SerializeToElement(hex);
    }

    public void SetFrameColor(FrameColor? fc)
    {
        Color = fc is null ? null : JsonSerializer.SerializeToElement(fc);
    }
}

public sealed class FrameColor
{
    [JsonPropertyName("background")] public string? Background { get; set; }
    [JsonPropertyName("border")] public string? Border { get; set; }
}
