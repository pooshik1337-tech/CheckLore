import pathlib, re

block = '''private static readonly StatusDefinition[] BaseStatuses =
    {
        new() { Id = "todo",        Label = "К выполнению",      Title = "К выполнению", Color = "#6b7280" },
        new() { Id = "in_progress", Label = "В работе",  Title = "В работе",     Color = "#3b82f6" },
        new() { Id = "done",        Label = "Готово",    Title = "Готово",       Color = "#16a34a" },
        new() { Id = "cancelled",   Label = "Отменено",  Title = "Отменено",     Color = "#b91c1c" },
    };'''

pat = r'private static readonly StatusDefinition\[\] BaseStatuses =\s*\{[^}]+\};'
for name in ["NoteWindow.axaml.cs","CardEditDialog.axaml.cs","KanbanView.axaml.cs","MainWindow.axaml.cs","BoardCanvas.axaml.cs","CardItemVm.cs"]:
    p = pathlib.Path(r"S:\CheckLore\CheckLore.App") / ("ViewModels" if "Vm" in name else "Views") / name
    if not p.exists():
        # try Views
        p = pathlib.Path(r"S:\CheckLore\CheckLore.App\Views") / name
    if not p.exists(): 
        print("skip", name); continue
    s = p.read_text(encoding="utf-8", errors="replace")
    s2, n = re.subn(pat, block, s, flags=re.S)
    if n:
        p.write_text(s2, encoding="utf-8")
        print("ok", name)
    else:
        print("no match", name)
print("done")
