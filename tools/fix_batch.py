import pathlib, re

root = pathlib.Path(r"S:\CheckLore\CheckLore.App")

# 1. Fix TODO labels to Russian everywhere (keep Id="todo")
replacements = [
    # patterns: Label = "TODO" / Title = "TODO" style
]
for p in root.rglob("*.cs"):
    sp = str(p)
    if "\\obj\\" in sp or "\\bin\\" in sp: continue
    s = p.read_text(encoding="utf-8", errors="replace")
    s2 = s
    # Replace Label = "TODO" (exact English)
    s2 = re.sub(r'Label\s*=\s*"TODO"', 'Label = "К выполнению"', s2)
    # Replace Title = "TODO" in status defs
    s2 = re.sub(r'Title\s*=\s*"TODO"', 'Title = "К выполнению"', s2)
    # Fix garbled "� ����������" variants for todo label/title
    s2 = s2.replace('Label = "� ����������"', 'Label = "К выполнению"')
    s2 = s2.replace('Title = "� ����������"', 'Title = "К выполнению"')
    if s2 != s:
        p.write_text(s2, encoding="utf-8")
        print("fixed cs:", p.name)

# 2. NoteWindow.axaml: tag placeholder, deadline -> keep for now but add placeholder
p = root / "Views" / "NoteWindow.axaml"
s = p.read_text(encoding="utf-8")
s2 = s
if 'PlaceholderText="введите тег заметки"' not in s2 and 'TagBox' in s2:
    s2 = s2.replace('<TextBox x:Name="TagBox" Classes="field-input"/>',
                    '<TextBox x:Name="TagBox" Classes="field-input" PlaceholderText="введите тег заметки"/>')
if s2 != s:
    p.write_text(s2, encoding="utf-8")
    print("fixed NoteWindow.axaml")

# 3. Window titles - empty for separate windows (keep MainWindow as "CheckLore")
for p in (root / "Views").glob("*.axaml"):
    s = p.read_text(encoding="utf-8")
    s2 = s
    if p.name == "MainWindow.axaml": continue
    # clear any non-empty Title on Window
    s2 = re.sub(r'(<Window\b[^>]*?)\bTitle="[^"]+"', r'\1Title=""', s2)
    # also UserControl titles not applicable
    if s2 != s:
        p.write_text(s2, encoding="utf-8")
        print("title cleared:", p.name)

# 4. Code-behind titles: remove CheckLore prefix
for p in (root / "Views").glob("*.axaml.cs"):
    s = p.read_text(encoding="utf-8")
    s2 = re.sub(r'Title\s*=\s*"CheckLore\s*[—\-]\s*"\s*\+\s*', 'Title = ', s)
    s2 = re.sub(r'\$"CheckLore\s*[—\-]\s*', '$"', s2)
    if s2 != s:
        p.write_text(s2, encoding="utf-8")
        print("title cb:", p.name)

# 5. Check window titles
for p in (root / "Views").glob("*.axaml"):
    s = p.read_text(encoding="utf-8")
    m = re.search(r'<Window\b[^>]*Title="([^"]*)"', s)
    if m and m.group(1) and p.name != "MainWindow.axaml":
        print("STILL HAS TITLE:", p.name, m.group(1))

print("done")
