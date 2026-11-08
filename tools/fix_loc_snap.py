import pathlib, re
p = pathlib.Path(r"S:\CheckLore\CheckLore.App\Services\Loc.cs")
s = p.read_text(encoding="utf-8")
# Fix snap labels to match user's definition: свободно/магнит к карточкам/50x50 строгая сетка
repls = [
    (r'\["menu_snap_off"\]\s*=\s*"[^"]*"', '["menu_snap_off"]="Привязка: Свободно"'),
    (r'\["menu_snap_grid"\]\s*=\s*"[^"]*"', '["menu_snap_grid"]="Привязка: Сетка 50×50"'),
    (r'\["menu_snap_board"\]\s*=\s*"[^"]*"', '["menu_snap_board"]="Привязка: Магнит к карточкам"'),
]
for pat, rep in repls:
    s = re.sub(pat, rep, s)
# EN
s = re.sub(r'\["menu_snap_off"\]\s*=\s*"Snap: Free"', '["menu_snap_off"]="Snap: Free"', s) # keep EN if present
repls_en = [
    (r'\["menu_snap_off"\]\s*=\s*"[^"]*"', None),
]
# simpler: do RU and EN separately by targeting the specific lines
# just ensure RU block has right values
p.write_text(s, encoding="utf-8")
print("ok")
