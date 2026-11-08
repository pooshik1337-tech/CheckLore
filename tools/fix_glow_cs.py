import pathlib, re
p = pathlib.Path(r"S:\CheckLore\CheckLore.App\Views\CardControl.axaml.cs")
s = p.read_text(encoding="utf-8")
# replace ApplyState body
s2 = re.sub(
    r'public void ApplyState\(\)\s*\{.*?        if \(vm\.CustomBackground is \{ \} custom\)\s*_root\.Background = custom;\s*else\s*_root\.ClearValue\(Border\.BackgroundProperty\);\s*\}',
    '''public void ApplyState()
    {
        if (DataContext is not CardItemVm vm) return;

        Classes.Set("type-note", vm.IsNote);
        Classes.Set("type-paragraph", vm.IsParagraph);
        Classes.Set("type-tome", vm.IsTome);
        Classes.Set("type-link", vm.IsLink);
        Classes.Set("type-image", vm.IsImage);
        Classes.Set("glow-on", GlowEnabled);
        Classes.Set("glow-gradient", GlowEnabled && GlowGradientEnabled);

        if (_root is null) return;

        if (vm.CustomBackground is { } custom)
            _root.Background = custom;
        else
            _root.ClearValue(Border.BackgroundProperty);
    }''',
    s, count=1, flags=re.S)
if s2==s: print('no match')
else:
    p.write_text(s2,encoding='utf-8'); print('ok')
