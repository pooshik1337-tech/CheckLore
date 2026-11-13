using System;
using System.ComponentModel;
using Avalonia.Data;
using Avalonia.Markup.Xaml;

namespace CheckLore.App.Services;

/// <summary>
/// Прокси для XAML-разметки: даёт биндинг на текущий язык и обновляет все
/// подписи при переключении RU/EN без перезапуска окна.
/// </summary>
public sealed class LocProxy : INotifyPropertyChanged
{
    public static LocProxy Instance { get; } = new();

    private LocProxy()
    {
        Loc.LanguageChanged += () =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
    }

    public string this[string key] => Loc.T(key);

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>
/// Использование в XAML: Text="{loc:Tr tb_save}".
/// </summary>
public sealed class TrExtension : MarkupExtension
{
    public TrExtension()
    {
    }

    public TrExtension(string key) => Key = key;

    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider)
        => new Binding
        {
            Source = LocProxy.Instance,
            Path = $"[{Key}]",
            Mode = BindingMode.OneWay,
        };
}
