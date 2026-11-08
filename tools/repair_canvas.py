import pathlib, re

p = pathlib.Path(r"S:\CheckLore\CheckLore.App\Views\BoardCanvas.axaml.cs")
s = p.read_text(encoding="utf-8")

# Remove all injected UpdateCollapsedFrameVisibility methods
# Pattern: from 'private void UpdateCollapsedFrameVisibility()' to the matching closing brace of that method
def remove_method(text):
    while 'private void UpdateCollapsedFrameVisibility()' in text:
        i = text.index('private void UpdateCollapsedFrameVisibility()')
        # find end by brace counting
        j = text.index('{', i)
        depth = 0
        k = j
        while k < len(text):
            if text[k] == '{': depth += 1
            elif text[k] == '}':
                depth -= 1
                if depth == 0:
                    k += 1
                    break
            k += 1
        # remove from i (possibly preceded by whitespace/newlines) to k
        start = i
        while start > 0 and text[start-1] in ' \t\r\n': start -= 1
        text = text[:start] + '\n' + text[k:].lstrip('\r\n')
    return text

s = remove_method(s)

# Fix BoardTool enum - remove trailing comma issues / ensure clean
s = s.replace('''public enum BoardTool
{
    Select,
    Pan,
    Zoom,
    Note,
    Paragraph,
    Tome,
    Checklist,
    Link,
    Frame,
    Image,
}''',
'''public enum BoardTool
{
    Select,
    Pan,
    Zoom,
    Note,
    Paragraph,
    Tome,
    Checklist,
    Link,
    Frame,
    Image,
}''')

# More robust: rebuild BoardTool
s = re.sub(r'public enum BoardTool\s*\{[^}]*Image,?\s*\}', '''public enum BoardTool
{
    Select,
    Pan,
    Zoom,
    Note,
    Paragraph,
    Tome,
    Checklist,
    Link,
    Frame,
    Image,
}''', s, count=1)

# Fix BoardSnapMode
s = re.sub(r'public enum BoardSnapMode\s*\{[^}]*Magnet,?\s*\}', '''public enum BoardSnapMode
{
    Off,
    Grid,
    Magnet,
}''', s, count=1)

# Remove stray extra closing braces that may have been left (heuristic: '}\n\n}\n\npublic sealed class BoardFilterState')
s = s.replace('}\n\n}\n\npublic sealed class BoardFilterState', '}\n\npublic sealed class BoardFilterState')

# Now insert the method properly inside BoardCanvas class
method = '''

    private void UpdateCollapsedFrameVisibility()
    {
        if (_board == null) return;
        var frames = _board.Items.Where(i => i.IsFrame).ToList();
        var collapsed = frames.Where(f => f.Collapsed == true).ToList();
        foreach (var vm in _vms)
        {
            if (vm.Model.IsFrame) { vm.IsHiddenByCollapsedFrame = false; continue; }
            bool hide = false;
            foreach (var f in collapsed)
            {
                var fhExpanded = f.H > 28 ? f.H : 120;
                var fx = f.X; var fy = f.Y; var fw = f.W;
                var ix = vm.Model.X; var iy = vm.Model.Y; var iw = vm.Model.W; var ih = vm.Model.H;
                if (ix < fx + fw && ix + iw > fx && iy < fy + fhExpanded && iy + ih > fy)
                { hide = true; break; }
            }
            vm.IsHiddenByCollapsedFrame = hide;
        }
    }
'''

if 'UpdateCollapsedFrameVisibility' not in s:
    # insert before ApplyFilters if present
    if '    private void ApplyFilters' in s:
        s = s.replace('    private void ApplyFilters', method + '\n    private void ApplyFilters')
    elif '    public void OnItemGeometryChanged' in s:
        s = s.replace('    public void OnItemGeometryChanged', method + '\n    public void OnItemGeometryChanged')
    else:
        # find end of BoardCanvas class - last closing brace; risky. insert before last }
        # better: before "private void ApplySearchClasses" or similar
        for anchor in ['    private void ApplySearchClasses', '    private void UpdateLinks', '    private string Snapshot']:
            if anchor in s:
                s = s.replace(anchor, method + '\n' + anchor)
                break
        else:
            print('no anchor found')

# ensure using System.Linq is present
if 'using System.Linq;' not in s:
    s = s.replace('using System.Collections.Generic;', 'using System.Collections.Generic;\nusing System.Linq;')

p.write_text(s, encoding="utf-8")
print("repaired")
