import pathlib, re
d = pathlib.Path(r"S:\CheckLore\CheckLore.App\Views")
for p in d.glob("*.axaml"):
    s = p.read_text(encoding="utf-8")
    s2 = re.sub(r'Title="CheckLore\s*[—\-]\s*[^"]*"', 'Title=""', s)
    if s2 != s:
        p.write_text(s2, encoding="utf-8")
        print(p.name)
# code-behind: remove "CheckLore — " / "CheckLore - " prefixes in Title assignments
for p in d.glob("*.axaml.cs"):
    s = p.read_text(encoding="utf-8")
    s2 = re.sub(r'Title\s*=\s*"CheckLore\s*[—\-]\s*"\s*\+\s*', 'Title = ', s)
    s2 = re.sub(r'Title\s*=\s*\$"CheckLore\s*[—\-]\s*\{', 'Title = $"{', s2)
    if s2 != s:
        p.write_text(s2, encoding="utf-8")
        print(p.name)
print("done")
