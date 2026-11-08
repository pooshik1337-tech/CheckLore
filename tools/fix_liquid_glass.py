import pathlib, re
p = pathlib.Path(r"S:\CheckLore\CheckLore.App\Services\ThemeService.cs")
s = p.read_text(encoding="utf-8")

# Make Liquid Glass semi-transparent (glass/haze effect)
s = re.sub(
    r'new ThemePalette\("liquid-glass", "Жидкое стекло", false,\s*"#[^"]+", "#[^"]+", "#[^"]+", "#[^"]+", "#[^"]+", "#[^"]+",\s*"#[^"]+", "#[^"]+", "#[^"]+", "#[^"]+", "#[^"]+",\s*"#[^"]+", "#[^"]+",\s*"#[^"]+", "#[^"]+", "#[^"]+", "#[^"]+", "#[^"]+", "#[^"]+",\s*"#[^"]+", "#[^"]+", "#[^"]+"\),',
    '''new ThemePalette("liquid-glass", "Жидкое стекло", false,
            "#B8EAF2FA", "#CCF7FAFD", "#C0ECF2F8", "#99B8CCE0", "#88A8C0D8", "#99C8D8E8",
            "#1A2533", "#3A4A5A", "#5A7088", "#007AFF", "#0055CC",
            "#A8DEECF8", "#99D0E0F0",
            "#CCFFF8E6", "#CCE8D48A", "#CCE8F2FF", "#CC8AB8E8", "#CCF0E8FF", "#CCC4A8E8",
            "#CCE6F8FA", "#CC8AC8D0", "#B8F0F4F8"),''',
    s, flags=re.S)
print("ok" if "B8EAF2FA" in s else "no")
p.write_text(s, encoding="utf-8")

# Soften Solarized more
p = pathlib.Path(r"S:\CheckLore\CheckLore.App\Services\ThemeService.cs")
s = p.read_text(encoding="utf-8")
s = s.replace('"#93a1a1", "#839496", "#657b83", "#268bd2", "#1a5f8f",',
              '"#9fb8b8", "#93a1a1", "#7a9199", "#268bd2", "#2a7abf",')
s = s.replace('"#073642", "#7a6a1a", "#073642", "#1f6f68", "#073642", "#4f4f8a",',
              '"#073642", "#5c5520", "#073642", "#1f5c56", "#073642", "#3f3f70",')
p.write_text(s, encoding="utf-8")
print("solarized softened")
