import pathlib, re
p = pathlib.Path(r"S:\CheckLore\CheckLore.App\Services\Loc.cs")
s = p.read_text(encoding="utf-8")

# Split at EN dict
en_marker = 'private static readonly Dictionary<string, string> En = new'
if en_marker not in s:
    print('no en'); exit(1)
ru, en = s.split(en_marker, 1)

# RU
ru = re.sub(r'\["menu_snap_off"\]="[^"]*"', '["menu_snap_off"]="Привязка: Свободно"', ru)
ru = re.sub(r'\["menu_snap_grid"\]="[^"]*"', '["menu_snap_grid"]="Привязка: Сетка 50×50"', ru)
ru = re.sub(r'\["menu_snap_board"\]="[^"]*"', '["menu_snap_board"]="Привязка: Магнит к карточкам"', ru)

# EN
en = re.sub(r'\["menu_snap_off"\]="[^"]*"', '["menu_snap_off"]="Snap: Free (slide)"', en)
en = re.sub(r'\["menu_snap_grid"\]="[^"]*"', '["menu_snap_grid"]="Snap: Grid 50×50"', en)
en = re.sub(r'\["menu_snap_board"\]="[^"]*"', '["menu_snap_board"]="Snap: Magnet to cards"', en)

s = ru + en_marker + en
p.write_text(s, encoding="utf-8")
print("ok")
