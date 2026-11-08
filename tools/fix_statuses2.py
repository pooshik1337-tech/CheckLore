import pathlib, re

block = '''private static readonly StatusDefinition[] BaseStatuses =
    {
        new() { Id = "todo",        Label = "К выполнению",      Title = "К выполнению", Color = "#6b7280" },
        new() { Id = "in_progress", Label = "В работе",  Title = "В работе",     Color = "#3b82f6" },
        new() { Id = "done",        Label = "Готово",    Title = "Готово",       Color = "#16a34a" },
        new() { Id = "cancelled",   Label = "Отменено",  Title = "Отменено",     Color = "#b91c1c" },
    };'''

# match from declaration to "    };"
pat = r'private static readonly StatusDefinition\[\] BaseStatuses\s*=\s*\{.*?\n    \};'
base = pathlib.Path(r"S:\CheckLore\CheckLore.App")
targets = [
    base/"Views/NoteWindow.axaml.cs",
    base/"Views/CardEditDialog.axaml.cs",
    base/"Views/KanbanView.axaml.cs",
    base/"Views/MainWindow.axaml.cs",
    base/"Views/BoardCanvas.axaml.cs",
    base/"ViewModels/CardItemVm.cs",
]
for p in targets:
    if not p.exists(): print("skip", p); continue
    s = p.read_text(encoding="utf-8", errors="replace")
    s2, n = re.subn(pat, block, s, count=1, flags=re.S)
    if n:
        p.write_text(s2, encoding="utf-8"); print("ok", p.name)
    else:
        print("no match", p.name)
        # debug: show context
        idx = s.find("BaseStatuses")
        if idx>=0: print("  ctx:", s[idx:idx+120])
print("done")
