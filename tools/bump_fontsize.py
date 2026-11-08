import re, pathlib
p = pathlib.Path(r"S:\CheckLore\CheckLore.App\Styles\AppStyles.axaml")
s = p.read_text(encoding="utf-8")
s2 = re.sub(r'<Setter Property="FontSize" Value="(\d+)"', lambda m: f'<Setter Property="FontSize" Value="{int(m.group(1))+2}"', s)
p.write_text(s2, encoding="utf-8")
print('ok')
