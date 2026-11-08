import pathlib, re
p = pathlib.Path(r"S:\CheckLore\CheckLore.App\Views\BoardCanvas.axaml.cs")
s = p.read_text(encoding="utf-8")

# Hook frame collapse toggle - match structurally
pat = r'(vm\.Model\.Collapsed\s*=\s*!vm\.IsCollapsed;\s*\n\s*vm\.Refresh\(\);\s*\n\s*if\s*\(control is FrameControl fc\)\s*fc\.ApplyState\(\);\s*\n)(\s*MarkChanged\(\);)'
repl = r'\1                UpdateCollapsedFrameVisibility();\n\2'
s2, n = re.subn(pat, repl, s)
if n:
    s = s2; print('hooked', n)
else:
    print('no match')
    # debug
    i = s.find('vm.Model.Collapsed = !vm.IsCollapsed')
    if i>=0: print(repr(s[i:i+220]))

# Also call after board set/load - find SetBoard method and add call near end
if 'SetBoard' in s and 'UpdateCollapsedFrameVisibility();' in s:
    # ensure it's called in SetBoard
    # find SetBoard
    m = re.search(r'public void SetBoard\(.*?\)\s*\{', s)
    if m:
        # find next UpdateLinks() or end of rebuild in SetBoard context? simpler: add after 'UpdateLinks()' calls that are in load path
        pass

# After building items from board - common pattern: foreach item add control, then UpdateLinks
# Add extra call: replace first 'UpdateLinks();\n        ApplySearchClasses' (we already did) - ok
# Also in LoadBoard / after _vms populated
s = s.replace('        RebuildFromBoard();', '        RebuildFromBoard();\n        UpdateCollapsedFrameVisibility();') if 'RebuildFromBoard' in s else s

p.write_text(s, encoding="utf-8")
print("done")
