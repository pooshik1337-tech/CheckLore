import pathlib
p = pathlib.Path(r"S:\CheckLore\CheckLore.App\Views\CalendarView.axaml.cs")
s = p.read_text(encoding="utf-8")
s = s.replace(
    'Background = day.Date == DateTime.Today ? new SolidColorBrush(Color.FromArgb(0x18, 0x4c, 0x8d, 0xff)) : GetBrush("AppPanel2"),',
    'Background = day.Date == DateTime.Today ? GetTodayBrush() : GetBrush("AppPanel2"),')
s = s.replace(
    'cell.Background = new SolidColorBrush(Color.FromArgb(0x18, 0x4c, 0x8d, 0xff));',
    'cell.Background = GetTodayBrush();')
if 'static IBrush GetTodayBrush' not in s:
    s = s.replace('    private static IBrush GetBrush(string key)',
'''    private static IBrush GetTodayBrush()
    {
        if (Application.Current?.Resources.TryGetValue("AppAccent", out var v) == true && v is ISolidColorBrush sb)
            return new SolidColorBrush(Color.FromArgb(0x28, sb.Color.R, sb.Color.G, sb.Color.B));
        return new SolidColorBrush(Color.FromArgb(0x28, 0x4c, 0x8d, 0xff));
    }

    private static IBrush GetBrush(string key)''')
p.write_text(s, encoding="utf-8")
print("ok")
