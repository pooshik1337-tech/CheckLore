import re, pathlib
root = pathlib.Path(r"S:\CheckLore\CheckLore.App")
for p in root.rglob("*.axaml"):
    if "\\obj\\" in str(p) or "\\bin\\" in str(p): continue
    if p.name == "AppStyles.axaml": continue
    s = p.read_text(encoding="utf-8")
    s2 = re.sub(r'FontSize="(\d+(?:\.\d+)?)"', lambda m: f'FontSize="{max(8, (float(m.group(1))+2)):.0f}"', s)
    if s2 != s:
        p.write_text(s2, encoding="utf-8")
        print(p.name)
print('done')
