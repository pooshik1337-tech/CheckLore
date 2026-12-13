using System.Text.Json.Serialization;

namespace CheckLore.Core.Models;

public sealed class AppSettings
{
    [JsonPropertyName("language")] public string Language { get; set; } = "ru";
    [JsonPropertyName("theme")] public string Theme { get; set; } = "sepia";
    [JsonPropertyName("autosaveTomeMinutes")] public int AutosaveTomeMinutes { get; set; } = 3;
    [JsonPropertyName("backupTomeMinutes")] public int BackupTomeMinutes { get; set; } = 10;
    [JsonPropertyName("boardAutosaveSeconds")] public int BoardAutosaveSeconds { get; set; } = 5;
    [JsonPropertyName("welcomeScreen")] public string WelcomeScreen { get; set; } = "menu";
    [JsonPropertyName("linkColor")] public string LinkColor { get; set; } = "#4c8dff";
    [JsonPropertyName("defaultCardOpacity")] public int DefaultCardOpacity { get; set; } = 85;
    [JsonPropertyName("cardColorOpacity")] public int CardColorOpacity { get; set; } = 50;
    [JsonPropertyName("defaultNewCardStatus")] public string DefaultNewCardStatus { get; set; } = "todo";
    [JsonPropertyName("cardGlow")] public bool CardGlow { get; set; } = true;
    [JsonPropertyName("cardGlowGradient")] public bool CardGlowGradient { get; set; } = false;
    [JsonPropertyName("customStatuses")] public List<StatusDefinition> CustomStatuses { get; set; } = new();
    [JsonPropertyName("autostartMode")] public string AutostartMode { get; set; } = "no";
    [JsonPropertyName("closeAction")] public string CloseAction { get; set; } = "close";
    [JsonPropertyName("tomeType")] public string TomeType { get; set; } = "markdown";
    [JsonPropertyName("uiFontSize")] public int UiFontSize { get; set; } = 14;
    [JsonPropertyName("editorFontFamily")] public string EditorFontFamily { get; set; } = "Segoe UI";
    [JsonPropertyName("editorFontSize")] public int EditorFontSize { get; set; } = 16;
    [JsonPropertyName("glassOpacity")] public int GlassOpacity { get; set; } = 72; // 0-100, прозрачность стекла
    [JsonPropertyName("calendarShowPreview")] public bool CalendarShowPreview { get; set; } = true;
    [JsonPropertyName("calendarCardHeightMonth")] public int CalendarCardHeightMonth { get; set; } = 22;
    [JsonPropertyName("calendarCardHeightWeek")] public int CalendarCardHeightWeek { get; set; } = 34;
    [JsonPropertyName("boardBackground")] public string BoardBackground { get; set; } = "PatternTopography";
    [JsonPropertyName("ai")] public AiSettings Ai { get; set; } = new();
    [JsonPropertyName("firstRunTipShown")] public bool FirstRunTipShown { get; set; }

    public AppSettings Clone()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(this);
        return System.Text.Json.JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
    }
}

public sealed class AiSettings
{
    [JsonPropertyName("provider")] public string Provider { get; set; } = "local";
    [JsonPropertyName("model")] public string Model { get; set; } = "qwen2.5-3b-instruct-q4_k_m.gguf";
    [JsonPropertyName("endpoint")] public string Endpoint { get; set; } = "local";
}

