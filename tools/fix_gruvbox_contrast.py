import pathlib, re
p = pathlib.Path(r"S:\CheckLore\CheckLore.App\Services\ThemeService.cs")
s = p.read_text(encoding="utf-8")
# Gruvbox: TextFaint #665c54 on dark bg is low contrast; bump to #928374
s = s.replace('"#ebdbb2", "#bdae93", "#665c54", "#d79921", "#458588",',
              '"#ebdbb2", "#d5c4a1", "#928374", "#d79921", "#689d6a",')
# also improve Gruvbox border/accent contrast a bit
p.write_text(s, encoding="utf-8")
print("ok")
