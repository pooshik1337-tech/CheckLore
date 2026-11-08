import pathlib

p = pathlib.Path(r"S:\CheckLore\CheckLore.App\Services\ThemeService.cs")
s = p.read_text(encoding="utf-8")

marker = 'Set(app, "AppImgBg", p.ImgBg);'
if marker not in s:
    print("marker not found")
    exit(1)

# replace from marker to the end of Apply's closing brace before the next private method
# Apply ends with "    }\n\n    private static void Set" or similar
old_block = '''        Set(app, "AppImgBg", p.ImgBg);
    }

    private static void Set(Application app, string key, string hex)'''
if old_block not in s:
    # try \r\n
    old_block = old_block.replace('\n', '\r\n')
if old_block not in s:
    # find dynamically
    idx = s.index(marker)
    # find next 'private static void Set'
    j = s.index('    private static void Set', idx)
    old_block = s[idx:j]

new_block = '''        Set(app, "AppImgBg", p.ImgBg);

        // Привязка акцента Fluent к теме (слайдеры, выделение, чекбоксы)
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
            app.Resources["SystemControlForegroundBaseHighBrush"] = new SolidColorBrush(Color.Parse(p.Text));
            app.Resources["SystemControlForegroundBaseMediumBrush"] = new SolidColorBrush(Color.Parse(p.TextDim));
        }
        catch { }
    }

    private static void Set(Application app, string key, string hex)'''

s = s.replace(old_block, new_block)
p.write_text(s, encoding="utf-8")
print("ok")
