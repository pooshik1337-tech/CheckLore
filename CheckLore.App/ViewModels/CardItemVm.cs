using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CheckLore.App.Services;
using CheckLore.Core.Constants;
using CheckLore.Core.Models;
using CheckLore.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CheckLore.App.ViewModels;

public sealed record ChecklistPreviewItem(bool Done, bool Star, string Text)
{
    public bool NotDone => !Done;
}

public sealed record FolderPreviewEntry(string Title, string Type, string? TomeType = null, string? Status = null)
{
    public string IconData => Type switch
    {
        "note" => "M6 2h9l5 5v13a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2Zm8 1.5V8h4.5 M8 13h8 M8 17h6",
        "paragraph" => "M4 6h16 M4 10h16 M4 14h12 M4 18h8",
        "tome" => (TomeType ?? "").ToLowerInvariant() == "checklist"
            ? "M9 11l2 2 4-4 M7 4h8l4 4v12a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2Z M7 16h10"
            : "M4 19.5A2.5 2.5 0 0 1 6.5 17H20 M6.5 2H20v20H6.5A2.5 2.5 0 0 1 4 19.5v-15A2.5 2.5 0 0 1 6.5 2Z",
        "link" => "M10 13a5 5 0 0 0 7.54.54l3-3a5 5 0 0 0-7.07-7.07l-1.72 1.71 M14 11a5 5 0 0 0-7.54-.54l-3 3a5 5 0 0 0 7.07 7.07l1.71-1.71",
        "image" => "M4 5a2 2 0 0 1 2-2h12a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V5Zm4 4a2 2 0 1 0 0-4 2 2 0 0 0 0 4Zm12 7-4-4-7 7 M20 15l-2-2-3 3",
        _ => "M6 2h9l5 5v13a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2Z"
    };
}

public partial class CardItemVm : ObservableObject
{
    private static List<StatusDefinition> BaseStatusList() => new()
    {
        new() { Id = StatusConstants.Todo,       Label = Loc.StatusTitle(StatusConstants.Todo),       Title = Loc.StatusTitle(StatusConstants.Todo),       Color = StatusConstants.TodoColor },
        new() { Id = StatusConstants.InProgress, Label = Loc.StatusTitle(StatusConstants.InProgress), Title = Loc.StatusTitle(StatusConstants.InProgress), Color = StatusConstants.InProgressColor },
        new() { Id = StatusConstants.Review,     Label = Loc.StatusTitle(StatusConstants.Review),     Title = Loc.StatusTitle(StatusConstants.Review),     Color = StatusConstants.ReviewColor },
        new() { Id = StatusConstants.Done,       Label = Loc.StatusTitle(StatusConstants.Done),       Title = Loc.StatusTitle(StatusConstants.Done),       Color = StatusConstants.DoneColor },
        new() { Id = "cancelled",                Label = Loc.StatusTitle("cancelled"),                Title = Loc.StatusTitle("cancelled"),                Color = "#b91c1c" },
    };

    private static readonly Dictionary<string, string> LabelMarks = new()
    {
        ["important"] = "!",
        ["question"] = "?",
        ["done"] = "вњ“",
    };

    private readonly ImageService? _images;
    private Bitmap? _bitmap;

    public CardItem Model { get; }
    public IReadOnlyList<StatusDefinition> Statuses { get; }

    public CardItemVm(
        CardItem model,
        IReadOnlyList<StatusDefinition>? statuses = null,
        ImageService? images = null)
    {
        Model = model;
        Statuses = statuses ?? Array.Empty<StatusDefinition>();
        _images = images;
        LoadImage();
        ReloadChecklistPreview();
    }

    public string Id => Model.Id;
    public string Type => Model.Type;

    public bool IsNote => Model.Type == "note";
    public bool IsParagraph => Model.Type == "paragraph";
    public bool IsTome => Model.Type == "tome";
    public bool IsLink => Model.Type == "link";
    public bool IsImage => Model.Type == "image";
    public bool IsFrame => Model.Type == "frame" || Model.Type == "folder";
    public bool IsFolder => Model.Type == "frame" || Model.Type == "folder";

    public string Title => Model.Title ?? Model.Type switch
    {
        "note" => Loc.T("type_note"),
        "paragraph" => Loc.T("type_paragraph"),
        "tome" => Loc.T("type_tome"),
        "link" => Loc.T("type_link"),
        "image" => "",
        "frame" or "folder" => Loc.T("frame_default"),
        _ => Loc.T("type_card"),
    };

    public string Content => Model.Content ?? "";
    public string Tag => Model.Tag ?? "";
    public string Url => Model.Url ?? "";
    public string Preview => Model.Preview ?? "";
    public string Status => Model.Status ?? "";
    public string Author => Model.Author ?? "";
    public string Deadline => Model.Deadline ?? "";
    public string TomeType => Model.TomeType ?? "markdown";
    public string FilePath => Model.FilePath ?? "";

    public bool HasTitle => !string.IsNullOrWhiteSpace(Title);
    public bool HasContent => !string.IsNullOrWhiteSpace(Content);
    public bool HasTag => !string.IsNullOrWhiteSpace(Tag);
    public bool HasUrl => !string.IsNullOrWhiteSpace(Url);
    public bool HasPreview => !string.IsNullOrWhiteSpace(Preview);

    public bool IsChecklistTome => IsTome && string.Equals(TomeType, "checklist", StringComparison.OrdinalIgnoreCase);
    public bool IsMarkdownTome => IsTome && string.Equals(TomeType, "markdown", StringComparison.OrdinalIgnoreCase);
    public bool IsOutlineTome => IsTome && string.Equals(TomeType, "outline", StringComparison.OrdinalIgnoreCase);
    public bool IsPlainTome => IsTome && string.Equals(TomeType, "plain", StringComparison.OrdinalIgnoreCase);
    public string TomeTypeLabel => (TomeType ?? "markdown").Trim().ToLowerInvariant() switch
    {
        "checklist" => Loc.T("tome_type_checklist"),
        "outline" => Loc.T("tome_type_outline"),
        "plain" => Loc.T("tome_type_plain"),
        _ => "MD Markdown",
    };
    public IReadOnlyList<ChecklistPreviewItem> ChecklistPreviewItems { get; private set; } = Array.Empty<ChecklistPreviewItem>();
    public bool HasChecklistPreview => IsChecklistTome && ChecklistPreviewItems.Count > 0;
    public bool ShowTomeTextPreview => IsTome && !HasChecklistPreview;

    public string MetaText
    {
        get
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(Author)) parts.Add(Author);
            if (Model.CreatedAt is { } ts && ts is > 0 and <= 253402300799999)
                parts.Add(DateTimeOffset.FromUnixTimeMilliseconds(ts).ToLocalTime().ToString("dd.MM.yyyy HH:mm"));
            if (!string.IsNullOrWhiteSpace(Deadline)) parts.Add(Loc.F("deadline_prefix", DeadlineFmt.ToDisplay(Deadline) ?? Deadline));
            return string.Join(" В· ", parts);
        }
    }

    public bool HasMeta => !string.IsNullOrWhiteSpace(MetaText);

    // ---------- СЃС‚Р°С‚СѓСЃС‹ ----------

    private StatusDefinition? FindStatus()
    {
        if (string.IsNullOrWhiteSpace(Status)) return null;
        return BaseStatusList().FirstOrDefault(s => s.Id == Status)
               ?? Statuses.FirstOrDefault(s => s.Id == Status);
    }

    public bool HasStatus => !string.IsNullOrWhiteSpace(Status);

    public string StatusLabel
    {
        get
        {
            var s = FindStatus();
            if (s is null) return Status;
            return !string.IsNullOrWhiteSpace(s.Label) ? s.Label
                 : !string.IsNullOrWhiteSpace(s.Title) ? s.Title
                 : s.Id;
        }
    }

    public IBrush StatusBrush
    {
        get
        {
            var hex = FindStatus()?.Color;
            return ParseBrush(hex, StatusConstants.TodoColor);
        }
    }

    // ---------- РјРµС‚РєРё ----------

    public string LabelsText =>
        string.Join(" ", (Model.Labels ?? new List<string>())
            .Where(LabelMarks.ContainsKey)
            .Select(id => LabelMarks[id]));

    public bool HasLabels => !string.IsNullOrWhiteSpace(LabelsText);

    public bool HasLabelImportant => Model.Labels?.Contains("important") == true;
    public bool HasLabelQuestion => Model.Labels?.Contains("question") == true;
    public bool HasLabelDone => Model.Labels?.Contains("done") == true;

    public bool IsLocked => Model.Locked == true;
    private bool _hiddenByFrame;
    public bool IsHiddenByCollapsedFrame { get => _hiddenByFrame; set { if (_hiddenByFrame != value) { _hiddenByFrame = value; OnPropertyChanged(nameof(IsVisibleOnBoard)); } } }
    public bool IsVisibleOnBoard => Model.Hidden != true && !_hiddenByFrame && string.IsNullOrWhiteSpace(Model.FolderId);
    public bool ShowStatusBadge => IsNote && HasStatus;
    public bool HasTitleOrStatus => HasTitle || ShowStatusBadge;
    public bool HasCardFooter => HasMeta || ShowStatusBadge;

    public IReadOnlyList<FolderPreviewEntry> FolderPreviewLines { get; private set; } = Array.Empty<FolderPreviewEntry>();
    public int FolderItemCount { get; private set; }
    public bool HasFolderPreview => IsFolder && FolderPreviewLines.Count > 0;
    public string FolderCountText => FolderItemCount.ToString();
    public void SetFolderPreview(IEnumerable<FolderPreviewEntry> lines, int count)
    {
        FolderPreviewLines = lines.Take(5).ToList();
        FolderItemCount = count;
        OnPropertyChanged(nameof(FolderPreviewLines));
        OnPropertyChanged(nameof(FolderItemCount));
        OnPropertyChanged(nameof(HasFolderPreview));
        OnPropertyChanged(nameof(FolderCountText));
    }

    // ---------- РїРѕРёСЃРє / С„РёР»СЊС‚СЂС‹ ----------

    private bool _isDimmed;
    private bool _isSearchHit;
    private bool _isFilteredOut;

    public bool IsDimmed
    {
        get => _isDimmed;
        set
        {
            if (_isDimmed == value) return;
            _isDimmed = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DisplayOpacity));
        }
    }

    public bool IsSearchHit
    {
        get => _isSearchHit;
        set
        {
            if (_isSearchHit == value) return;
            _isSearchHit = value;
            OnPropertyChanged();
        }
    }

    public bool IsFilteredOut
    {
        get => _isFilteredOut;
        set
        {
            if (_isFilteredOut == value) return;
            _isFilteredOut = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DisplayOpacity));
            OnPropertyChanged(nameof(IsInteractive));
        }
    }

    public double DisplayOpacity =>
        CardOpacity * (IsFilteredOut ? 0.1 : IsDimmed ? 0.25 : 1.0);

    public bool IsInteractive => !IsFilteredOut;

    // ---------- РІР»РѕР¶РµРЅРёСЏ ----------

    public int AttachmentCount => Model.Attachments?.Count ?? 0;
    public bool HasAttachments => AttachmentCount > 0;
    public string AttachmentText => AttachmentCount == 1 ? Loc.T("attachment_one") : Loc.F("attachment_many", AttachmentCount);

    // ---------- РёР·РѕР±СЂР°Р¶РµРЅРёРµ ----------

    public Bitmap? ImageSource => _bitmap;
    public bool HasImage => _bitmap != null;
    public bool IsBlankImage => IsImage && _bitmap == null;
    public bool IsImageOnly => IsImage && _bitmap != null && !HasTitle && !HasTag;

    public void ReloadImage()
    {
        LoadImage();
        OnPropertyChanged(nameof(ImageSource));
        OnPropertyChanged(nameof(HasImage));
        OnPropertyChanged(nameof(IsBlankImage));
        OnPropertyChanged(nameof(IsImageOnly));
    }

    private void LoadImage()
    {
        _bitmap?.Dispose();
        _bitmap = null;
        if (!IsImage) return;

        var path = _images?.Resolve(Model.Src) ?? (File.Exists(Model.Src) ? Model.Src : null);
        if (path is null) return;

        try
        {
            using var stream = File.OpenRead(path);
            _bitmap = new Bitmap(stream);
        }
        catch
        {
            _bitmap = null;
        }
    }

    // ---------- С†РІРµС‚ / РїСЂРѕР·СЂР°С‡РЅРѕСЃС‚СЊ ----------

    public string? SimpleColorHex => Model.SimpleColorHex;

    public string? EffectiveBackgroundHex { get; private set; }
    public double EffectiveBackgroundOpacity { get; private set; } = 0.5;

    public void ApplyEffectiveColor(string? hex, double opacity01)
    {
        EffectiveBackgroundHex = hex;
        EffectiveBackgroundOpacity = Math.Clamp(opacity01, 0.0, 1.0);
        OnPropertyChanged(nameof(HasCustomBackground));
        OnPropertyChanged(nameof(CustomBackground));
    }

    public bool HasCustomBackground => !string.IsNullOrWhiteSpace(EffectiveBackgroundHex ?? SimpleColorHex);
    public IBrush? CustomBackground
    {
        get
        {
            var hex = EffectiveBackgroundHex ?? SimpleColorHex;
            if (string.IsNullOrWhiteSpace(hex)) return null;
            var c = CssColor.Parse(hex, Colors.Transparent);
            var a = (byte)Math.Clamp((int)Math.Round(255 * EffectiveBackgroundOpacity), 0, 255);
            return new SolidColorBrush(Color.FromArgb(a, c.R, c.G, c.B));
        }
    }

    public double CardOpacity
    {
        get
        {
            var value = Model.Opacity;
            if (value is null) return 1.0;
            return value > 1 ? Math.Clamp(value.Value / 100.0, 0.1, 1.0)
                             : Math.Clamp(value.Value, 0.1, 1.0);
        }
    }

    // ---------- СЂР°РјРєРё ----------

    public IBrush FrameBorderBrush
    {
        get
        {
            if (IsFolder)
            {
                if (Application.Current?.Resources.TryGetValue("AppTextDim", out var v) == true && v is IBrush b) return b;
                if (Application.Current?.Resources.TryGetValue("AppBorder", out var v2) == true && v2 is IBrush b2) return b2;
                return new SolidColorBrush(Color.Parse("#808080"));
            }
            return CssColor.Brush(Model.FrameColorObj?.Border, "#4c8dff");
        }
    }

    public IBrush FrameBackground
    {
        get
        {
            if (IsFolder)
            {
                if (Application.Current?.Resources.TryGetValue("AppPanel", out var v) == true && v is IBrush b) return b;
                return new SolidColorBrush(Color.Parse("#2a2a2a"));
            }
            return CssColor.Brush(Model.FrameColorObj?.Background, "#154c8dff");
        }
    }

    public IBrush FrameHeaderBrush
    {
        get
        {
            if (IsFolder)
            {
                if (Application.Current?.Resources.TryGetValue("AppPanel2", out var v) == true && v is IBrush b) return b;
                return new SolidColorBrush(Color.Parse("#333333"));
            }
            return new SolidColorBrush(Color.FromArgb(0x1F, 0x4c, 0x8d, 0xff));
        }
    }

    public bool IsCollapsed => Model.Collapsed == true;
    public double FrameHeight => IsCollapsed ? 30 : H;

    // ---------- СЂР°Р·РјРµСЂС‹ ----------

    [ObservableProperty] private double _w;
    [ObservableProperty] private double _h;
    [ObservableProperty] private bool _isSelected;

    public void SyncSize()
    {
        W = Model.W;
        H = Model.H;
        OnPropertyChanged(nameof(FrameHeight));
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Content));
        OnPropertyChanged(nameof(Tag));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(Url));
        OnPropertyChanged(nameof(Preview));
        OnPropertyChanged(nameof(Author));
        OnPropertyChanged(nameof(Deadline));
        OnPropertyChanged(nameof(HasTitle));
        OnPropertyChanged(nameof(HasContent));
        OnPropertyChanged(nameof(HasTag));
        OnPropertyChanged(nameof(HasUrl));
        OnPropertyChanged(nameof(HasPreview));
        OnPropertyChanged(nameof(MetaText));
        OnPropertyChanged(nameof(HasMeta));
        OnPropertyChanged(nameof(HasCardFooter));
        OnPropertyChanged(nameof(HasStatus));
        OnPropertyChanged(nameof(StatusLabel));
        OnPropertyChanged(nameof(StatusBrush));
        OnPropertyChanged(nameof(LabelsText));
        OnPropertyChanged(nameof(HasLabels));
        OnPropertyChanged(nameof(HasLabelImportant));
        OnPropertyChanged(nameof(HasLabelQuestion));
        OnPropertyChanged(nameof(HasLabelDone));
        OnPropertyChanged(nameof(IsLocked));
        OnPropertyChanged(nameof(IsVisibleOnBoard));
        OnPropertyChanged(nameof(ShowStatusBadge));
        OnPropertyChanged(nameof(HasTitleOrStatus));
        OnPropertyChanged(nameof(HasCardFooter));
        OnPropertyChanged(nameof(AttachmentCount));
        OnPropertyChanged(nameof(HasAttachments));
        OnPropertyChanged(nameof(AttachmentText));
        OnPropertyChanged(nameof(SimpleColorHex));
        OnPropertyChanged(nameof(HasCustomBackground));
        OnPropertyChanged(nameof(CustomBackground));
        OnPropertyChanged(nameof(CardOpacity));
        OnPropertyChanged(nameof(DisplayOpacity));
        OnPropertyChanged(nameof(IsInteractive));
        OnPropertyChanged(nameof(FrameBorderBrush));
        OnPropertyChanged(nameof(FrameBackground));
        OnPropertyChanged(nameof(FrameHeaderBrush));
        OnPropertyChanged(nameof(IsCollapsed));
        OnPropertyChanged(nameof(FrameHeight));
        OnPropertyChanged(nameof(IsFolder));
        ReloadChecklistPreview();
        OnPropertyChanged(nameof(TomeType));
        OnPropertyChanged(nameof(IsChecklistTome));
        OnPropertyChanged(nameof(IsMarkdownTome));
        OnPropertyChanged(nameof(IsOutlineTome));
        OnPropertyChanged(nameof(IsPlainTome));
        OnPropertyChanged(nameof(TomeTypeLabel));
        OnPropertyChanged(nameof(ChecklistPreviewItems));
        OnPropertyChanged(nameof(HasChecklistPreview));
        OnPropertyChanged(nameof(ShowTomeTextPreview));
        OnPropertyChanged(nameof(FolderPreviewLines));
        OnPropertyChanged(nameof(FolderItemCount));
        OnPropertyChanged(nameof(HasFolderPreview));
        OnPropertyChanged(nameof(FolderCountText));
        ReloadImage();
        SyncSize();
    }

    private void ReloadChecklistPreview()
    {
        if (!IsTome)
        {
            ChecklistPreviewItems = Array.Empty<ChecklistPreviewItem>();
            return;
        }

        try
        {
            var path = Model.FilePath ?? "";
            if (!File.Exists(path))
            {
                var tomesDir = new WorkspaceService().TomesDir;
                var p2 = Path.Combine(tomesDir, path);
                path = File.Exists(p2) ? p2 : path;
            }

            var source = "";
            if (File.Exists(path))
            {
                var json = File.ReadAllText(path);
                try
                {
                    var tome = System.Text.Json.JsonSerializer.Deserialize<Tome>(json,
                        new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    source = tome?.Content ?? "";
                    // РџРѕРґС…РІР°С‚С‹РІР°РµРј С‚РёРї РёР· С„Р°Р№Р»Р°, РµСЃР»Рё РєР°СЂС‚РѕС‡РєР° СѓСЃС‚Р°СЂРµР»Р°.
                    if (tome != null && !string.IsNullOrWhiteSpace(tome.TomeType) &&
                        !string.Equals(Model.TomeType, tome.TomeType, StringComparison.OrdinalIgnoreCase))
                        Model.TomeType = tome.TomeType;
                }
                catch
                {
                    source = json; // fallback: СЃС‚Р°СЂС‹Р№/РЅРµСЃС‚Р°РЅРґР°СЂС‚РЅС‹Р№ С„РѕСЂРјР°С‚
                }
            }

            var isChecklist = string.Equals(Model.TomeType, "checklist", StringComparison.OrdinalIgnoreCase);
            if (!isChecklist)
            {
                ChecklistPreviewItems = Array.Empty<ChecklistPreviewItem>();
                return;
            }

            var items = new List<ChecklistPreviewItem>();
            foreach (var raw in (source ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                var t = raw.TrimStart();
                bool done = false, isTask = false;
                if (t.StartsWith("- [x]", StringComparison.OrdinalIgnoreCase) || t.StartsWith("* [x]", StringComparison.OrdinalIgnoreCase))
                { done = true; isTask = true; t = t.Length > 5 ? t[5..].TrimStart() : ""; }
                else if (t.StartsWith("- [ ]", StringComparison.Ordinal) || t.StartsWith("* [ ]", StringComparison.Ordinal))
                { isTask = true; t = t.Length > 5 ? t[5..].TrimStart() : ""; }
                else if (raw.Length > 0 && char.IsWhiteSpace(raw[0])) continue; // РѕРїРёСЃР°РЅРёРµ вЂ” РїСЂРѕРїСѓСЃРєР°РµРј РІ РїСЂРµРІСЊСЋ
                if (!isTask) continue;
                var star = t.StartsWith("в…") || t.StartsWith("в­ђ") || t.StartsWith("[*]") || t.StartsWith("[!]");
                if (t.StartsWith("в…") || t.StartsWith("в­ђ")) t = t[1..].TrimStart();
                else if (t.StartsWith("[*]") || t.StartsWith("[!]")) t = t[3..].TrimStart();
                if (t.Length > 60) t = t[..60] + "вЂ¦";
                items.Add(new ChecklistPreviewItem(done, star, t));
                if (items.Count >= 6) break;
            }
            ChecklistPreviewItems = items;
        }
        catch
        {
            ChecklistPreviewItems = Array.Empty<ChecklistPreviewItem>();
        }
    }

    public static IBrush ParseBrush(string? value, string fallback)
        => CssColor.Brush(value, fallback);
}






