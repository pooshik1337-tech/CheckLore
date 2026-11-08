import pathlib, re
p = pathlib.Path(r"S:\CheckLore\CheckLore.App\Views\BoardCanvas.axaml.cs")
s = p.read_text(encoding="utf-8")
# replace the inline status list containing todo around 1117
s2 = re.sub(
    r'new\(\)\s*\{\s*Id\s*=\s*"todo"[^}]*Label\s*=\s*"[^"]*"[^}]*\},\s*\n\s*new\(\)\s*\{\s*Id\s*=\s*"in_progress"[^}]*\},\s*\n\s*new\(\)\s*\{\s*Id\s*=\s*"done"[^}]*\},\s*\n\s*new\(\)\s*\{\s*Id\s*=\s*"cancelled"[^}]*\},',
    '''new() { Id = "todo",        Label = "К выполнению",      Title = "К выполнению",        Color = "#6b7280" },
            new() { Id = "in_progress", Label = "В работе",  Title = "В работе",       Color = "#3b82f6" },
            new() { Id = "done",        Label = "Готово",    Title = "Готово",         Color = "#22c55e" },
            new() { Id = "cancelled",   Label = "Отменено",  Title = "Отменено",       Color = "#ef4444" },''',
    s)
if s2!=s: p.write_text(s2,encoding="utf-8"); print("ok")
else: print("no match")
# also fix any other "TODO" label remnants visible to user
s = p.read_text(encoding="utf-8")
s2 = re.sub(r'Header\s*=\s*"\u2713\s*TODO"', 'Header = "✓ К выполнению"', s)
s2 = re.sub(r'Label\s*=\s*"TODO"', 'Label = "К выполнению"', s2)
if s2!=s: p.write_text(s2,encoding="utf-8"); print("ok2")
