using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CheckLore.App.Services;
using CheckLore.Core.Models;
using CheckLore.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CheckLore.App.ViewModels;

public partial class CardItemVm : ObservableObject
{
    private static readonly StatusDefinition[] BaseStatuses =
    {
        new() { Id = "todo",        Label = "TODO",      Title = "К выполнению", Color = "#6b7280" },
        new() { Id = "in_progress", Label = "В работе",  Title = "В работе",     Color = "#3b82f6" },
        new() { Id = "done",        Label = "Готово",    Title = "Готово",       Color = "#16a34a" },
        new() { Id = "cancelled",   Label = "Отменено",  Title = "Отменено",     Color = "#b91c1c" },
    };

    private static readonly Dictionary<string, string> LabelMarks = new()
    {
        ["important"] = "!",
        ["question"] = "?",
        ["done"] = "✓",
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
    }

    public string Id => Model.Id;
    public string Type => Model.Type;

    public bool IsNote => Model.Type == "note";
    public bool IsParagraph => Model.Type == "paragraph";
    public bool IsTome => Model.Type == "tome";
    public bool IsLink => Model.Type == "link";
    public bool IsImage => Model.Type == "image";
    public bool IsFrame => Model.Type == "frame";

    public string Title => Model.Title ?? Model.Type switch
    {
        "note" => "Заметка",
        "paragraph" => "Абзац",
        "tome" => "Том",
        "link" => "Ссылка",
        "image" => "",
        "frame" => "Область",
        _ => "Карточка",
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

    public string MetaText
    {
        get
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(Author)) parts.Add(Author);
            if (Model.CreatedAt is { } ts)
                parts.Add(DateTimeOffset.FromUnixTimeMilliseconds(ts).ToLocalTime().ToString("dd.MM.yyyy HH:mm"));
            if (!string.IsNullOrWhiteSpace(Deadline)) parts.Add("до " + Deadline);
            return string.Join(" · ", parts);
        }
    }

    public bool HasMeta => !string.IsNullOrWhiteSpace(MetaText);

    // ---------- статусы ----------

    private StatusDefinition? FindStatus()
    {
        if (string.IsNullOrWhiteSpace(Status)) return null;
        return BaseStatuses.FirstOrDefault(s => s.Id == Status)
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
            return ParseBrush(hex, "#6b7280");
        }
    }

    // ---------- метки ----------

    public string LabelsText =>
        string.Join(" ", (Model.Labels ?? new List<string>())
            .Where(LabelMarks.ContainsKey)
            .Select(id => LabelMarks[id]));

    public bool HasLabels => !string.IsNullOrWhiteSpace(LabelsText);

    public bool HasLabelImportant => Model.Labels?.Contains("important") == true;
    public bool HasLabelQuestion => Model.Labels?.Contains("question") == true;
    public bool HasLabelDone => Model.Labels?.Contains("done") == true;

    public bool IsLocked => Model.Locked == true;
    public bool IsVisibleOnBoard => Model.Hidden != true;
    public bool ShowStatusBadge => IsNote && HasStatus;

    // ---------- поиск / фильтры ----------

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

    // ---------- вложения ----------

    public int AttachmentCount => Model.Attachments?.Count ?? 0;
    public bool HasAttachments => AttachmentCount > 0;
    public string AttachmentText => AttachmentCount == 1 ? "1 вложение" : $"{AttachmentCount} вложений";

    // ---------- изображение ----------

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

    // ---------- цвет / прозрачность ----------

    public string? SimpleColorHex => Model.SimpleColorHex;
    public bool HasCustomBackground => !string.IsNullOrWhiteSpace(SimpleColorHex);
    public IBrush? CustomBackground => HasCustomBackground
        ? new SolidColorBrush(CssColor.Parse(SimpleColorHex, Colors.Transparent))
        : null;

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

    // ---------- рамки ----------

    public IBrush FrameBorderBrush => CssColor.Brush(Model.FrameColorObj?.Border, "#4c8dff");

    public IBrush FrameBackground =>
        CssColor.Brush(Model.FrameColorObj?.Background, "#154c8dff");

    public IBrush FrameHeaderBrush =>
        new SolidColorBrush(Color.FromArgb(0x1F, 0x4c, 0x8d, 0xff));

    public bool IsCollapsed => Model.Collapsed == true;
    public double FrameHeight => IsCollapsed ? 28 : H;

    // ---------- размеры ----------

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
        ReloadImage();
        SyncSize();
    }

    public static IBrush ParseBrush(string? value, string fallback)
        => CssColor.Brush(value, fallback);
}
