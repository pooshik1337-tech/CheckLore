import pathlib

p = pathlib.Path(r"S:\CheckLore\CheckLore.App\Services\ThemeService.cs")
s = p.read_text(encoding="utf-8")

old = '        Set(app, "AppImgBg", p.ImgBg);\n    }\n\n    private static void Set(Application app, string key, string hex)'
if old not in s:
    print("no match")
else:
    new = '''        Set(app, "AppImgBg", p.ImgBg);

        // Привязка акцента Fluent к теме (слайдеры, выделение, чекбоксы и т.д.)
        try
        {
            var accent = Color.Parse(p.Accent);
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
            app.Resources["SystemControlHighlightAltBaseHighBrush"] = new SolidColorBrush(Color.Parse(p.Text));
            app.Resources["SystemControlForegroundBaseHighBrush"] = new SolidColorBrush(Color.Parse(p.Text));
            app.Resources["SystemControlForegroundBaseMediumBrush"] = new SolidColorBrush(Color.Parse(p.TextDim));
        }
        catch { }
    }

    private static void Set(Application app, string key, string hex)'''
    s = s.replace(old, new)
    p.write_text(s, encoding="utf-8")
    print("ok")
