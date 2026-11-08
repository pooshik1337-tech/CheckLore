import pathlib, re
p=pathlib.Path(r'S:\CheckLore\CheckLore.App\Views\MainWindow.axaml')
s=p.read_text(encoding='utf-8')
idx = s.find('AddCardBtn')
chunk = s[idx:idx+300]
chunk2 = re.sub(r'ToolTip\.Tip="[^"]*"', 'ToolTip.Tip="Создать карточку"', chunk)
if chunk2!=chunk:
    s = s[:idx]+chunk2+s[idx+300:]
    p.write_text(s,encoding='utf-8'); print('ok')
else: print('no')
