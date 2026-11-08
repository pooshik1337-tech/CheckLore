import pathlib, re
p = pathlib.Path(r"S:\CheckLore\CheckLore.App\Views\MainWindow.axaml")
s = p.read_text(encoding="utf-8")
s2 = re.sub(r'(Name="AddCardBtn"[^>]*?)ToolTip\.Tip="[^"]*"', r'\1ToolTip.Tip="Создать карточку"', s)
if s2!=s: p.write_text(s2,encoding="utf-8"); print("ok")
else: print("no match")
