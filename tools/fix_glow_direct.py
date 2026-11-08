import pathlib, re
p = pathlib.Path(r"S:\CheckLore\CheckLore.App\Views\CardControl.axaml.cs")
s = p.read_text(encoding="utf-8")

new_method = r'''    public void ApplyState()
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

        // custom bg
        if (vm.CustomBackground is { } custom)
            _root.Background = custom;
        else
            _root.ClearValue(Border.BackgroundProperty);

        // Свечение напрямую (надёжнее стилей)
        if (GlowEnabled)
        {
            var (border, glow, glowHover) = vm.IsNote ? ("#B3FFD43B", "#66FFD43B", "#88FFD43B")
                : vm.IsParagraph ? ("#B34DABF7", "#664DABF7", "#884DABF7")
                : vm.IsTome ? ("#B3B197FC", "#66B197FC", "#88B197FC")
                : vm.IsLink ? ("#B3F783AC", "#66F783AC", "#88F783AC")
                : vm.IsImage ? ("#B338D9A9", "#6638D9A9", "#8838D9A9")
                : ("#66FFFFFF", "#33FFFFFF", "#55FFFFFF");

            if (GlowGradientEnabled)
            {
                var (c1, c2, gs) = vm.IsNote ? ("#F6D365", "#FDA085", "#80FDA085")
                    : vm.IsParagraph ? ("#4FACFE", "#00F2FE", "#8000F2FE")
                    : vm.IsTome ? ("#A18CD1", "#FBC2EB", "#80FBC2EB")
                    : vm.IsLink ? ("#FF9A9E", "#FECFEF", "#80FECFEF")
                    : vm.IsImage ? ("#43E97B", "#38F9D7", "#8038F9D7")
                    : ("#88CCFF", "#CC88FF", "#6688CCFF");
                try
                {
                    _root.BorderBrush = new Avalonia.Media.LinearGradientBrush
                    {
                        StartPoint = new Avalonia.RelativePoint(0, 0, Avalonia.RelativeUnit.Relative),
                        EndPoint = new Avalonia.RelativePoint(1, 1, Avalonia.RelativeUnit.Relative),
                        GradientStops = { new Avalonia.Media.GradientStop(Avalonia.Media.Color.Parse(c1), 0), new Avalonia.Media.GradientStop(Avalonia.Media.Color.Parse(c2), 1) }
                    };
                }
                catch { try { _root.BorderBrush = Avalonia.Media.Brush.Parse(border); } catch { } }
                try { _root.BoxShadow = Avalonia.Media.BoxShadows.Parse($"0 2 8 0 #40000000, 0 0 12 3 {gs}"); } catch { }
            }
            else
            {
                try { _root.BorderBrush = Avalonia.Media.Brush.Parse(border); } catch { }
                try { _root.BoxShadow = Avalonia.Media.BoxShadows.Parse($"0 2 8 0 #40000000, 0 0 10 2 {glow}"); } catch { }
            }
        }
        else
        {
            // сброс к стилям по типу
            _root.ClearValue(Border.BorderBrushProperty);
            try { _root.BoxShadow = Avalonia.Media.BoxShadows.Parse("0 2 8 0 #40000000"); } catch { }
        }
    }'''

s2 = re.sub(r'public void ApplyState\(\)\s*\{.*?\n    \}', new_method, s, count=1, flags=re.S)
# The regex above is greedy in a bad way; do targeted replace
# better: find method start and balance braces
if 'Свечение напрямую' not in s2 or s2 == s:
    # manual: replace from 'public void ApplyState()' to 'public void SetSelected'
    i = s.find('public void ApplyState()')
    j = s.find('public void SetSelected(bool selected)')
    if i>=0 and j>i:
        s = s[:i] + new_method + '\n\n    ' + s[j:]
        p.write_text(s,encoding='utf-8'); print('ok')
    else:
        print('no', i, j)
else:
    p.write_text(s2,encoding='utf-8'); print('ok')
