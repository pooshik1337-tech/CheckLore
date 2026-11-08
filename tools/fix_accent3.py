import pathlib

p = pathlib.Path(r"S:\CheckLore\CheckLore.App\Services\ThemeService.cs")
s = p.read_text(encoding="utf-8")

# Replace the Apply method's tail to add accent mapping
# Find: Set(app, "AppImgBg", palette.ImgBg); followed by closing brace of Apply
old = '        Set(app, "AppImgBg", palette.ImgBg);\r\n    }\r\n\r\n    private static void Set'
if old not in s:
    old = old.replace('\r\n', '\n')
if old not in s:
    print('no match')
    # try to locate
    i = s.find('AppImgBg')
    print(s[i:i+80] if i>=0 else 'nf')
    exit(1)

new = '''        Set(app, "AppImgBg", palette.ImgBg);

        // Привязка акцента Fluent к теме (слайдеры, выделение, чекбоксы)
        try
        {
            var accent = Color.Parse(palette.Accent);
            var ab = new SolidColorBrush(accent);
            app.Resources["SystemAccentColor"] = accent;
            app.Resources["SystemAccentColorDark1"] = accent;
            app.Resources["SystemAccentColorDark2"] = accent;
            app.Resources["SystemAccentColorDark3"] = accent;
            app.Resources["SystemAccentColorLight1"] = accent;
            app.Resources["SystemAccentColorLight2"] = accent;
            app.Resources["SystemAccentColorLight3"] = accent;
            foreach (var k in new[]{
                "SystemControlHighlightAccentBrush","SystemControlHighlightAltAccentBrush",
                "SystemControlForegroundAccentBrush",
                "SliderTrackValueFill","SliderTrackValueFillPointerOver","SliderTrackValueFillPressed",
                "SliderThumbBackground","SliderThumbBackgroundPointerOver","SliderThumbBackgroundPressed",
                "SystemControlHighlightListAccentLowBrush","SystemControlHighlightListAccentMediumBrush","SystemControlHighlightListAccentHighBrush",
                "CheckBoxCheckBackgroundFillChecked","CheckBoxCheckBackgroundFillCheckedPointerOver","CheckBoxCheckBackgroundFillCheckedPressed",
                "ToggleSwitchFillOn","ToggleSwitchFillOnPointerOver","ToggleSwitchFillOnPressed"
            })
                app.Resources[k] = ab;
            app.Resources["SystemControlForegroundBaseHighBrush"] = new SolidColorBrush(Color.Parse(palette.Text));
            app.Resources["SystemControlForegroundBaseMediumBrush"] = new SolidColorBrush(Color.Parse(palette.TextDim));
        }
        catch { }
    }

    private static void Set'''
s = s.replace(old, new)
p.write_text(s, encoding="utf-8")
print("ok")
