import pathlib, re

p = pathlib.Path(r"S:\CheckLore\CheckLore.App\Services\ThemeService.cs")
s = p.read_text(encoding="utf-8")

# Fix Solarized - muted, proper contrast
s2 = re.sub(
    r'new ThemePalette\("solarized",\s*"[^"]*",\s*true,.*?\),\s*\n\s*new ThemePalette\("gruvbox"',
    '''new ThemePalette("solarized", "Соляризованная", true,
            "#002b36", "#073642", "#073642", "#586e75", "#001f27", "#586e75",
            "#93a1a1", "#839496", "#657b83", "#268bd2", "#1a5f8f",
            "#002b36", "#073642",
            "#073642", "#7a6a1a", "#073642", "#1f6f68", "#073642", "#4f4f8a",
            "#073642", "#1a5f8f", "#002b36"),

        new ThemePalette("gruvbox"''',
    s, count=1, flags=re.S)
if s2 == s:
    print("solarized no match")
else:
    s = s2
    print("solarized ok")

# Add Liquid Glass before catppuccin if not present
if "liquid-glass" not in s:
    theme = '''
        new ThemePalette("liquid-glass", "Жидкое стекло", false,
            "#e8f0f8", "#f5f8fc", "#edf2f8", "#d8e4f0", "#c8d8e8", "#d0dce8",
            "#1a2533", "#4a5a6a", "#7a8a9a", "#007aff", "#0055cc",
            "#eef4fa", "#d8e4f0",
            "#fff8e6", "#e8d48a", "#e8f2ff", "#8ab8e8", "#f0e8ff", "#c4a8e8",
            "#e6f8fa", "#8ac8d0", "#f0f4f8"),
'''
    s = s.replace('        new ThemePalette("catppuccin", "Кофе с молоком", false,',
                  theme + '        new ThemePalette("catppuccin", "Кофе с молоком", false,')
    print("liquid ok")
else:
    print("liquid exists")

p.write_text(s, encoding="utf-8")
print("done")
