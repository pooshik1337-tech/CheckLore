import pathlib, re

# 1) CardItemVm: add IsHiddenByCollapsedFrame
p = pathlib.Path(r"S:\CheckLore\CheckLore.App\ViewModels\CardItemVm.cs")
s = p.read_text(encoding="utf-8-sig")
if 'IsHiddenByCollapsedFrame' not in s:
    # add field/property
    s = s.replace('    public bool IsVisibleOnBoard => Model.Hidden != true;',
                  '    private bool _hiddenByFrame;\n    public bool IsHiddenByCollapsedFrame { get => _hiddenByFrame; set { if (_hiddenByFrame != value) { _hiddenByFrame = value; OnPropertyChanged(nameof(IsVisibleOnBoard)); } } }\n    public bool IsVisibleOnBoard => Model.Hidden != true && !_hiddenByFrame;')
    # in Refresh, notify if needed? not necessary
    p.write_text(s, encoding="utf-8")
    print("vm ok")
else:
    print("vm skip")

# 2) BoardCanvas: add visibility update for collapsed frames
p = pathlib.Path(r"S:\CheckLore\CheckLore.App\Views\BoardCanvas.axaml.cs")
s = p.read_text(encoding="utf-8")

method = r'''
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
                var fh = 28.0; // collapsed height
                // check if item center is within frame's collapsed/full width area and frame's original region?
                // "скрываются вместе с областью" - hide items that are inside the frame
                // use frame's X,Y,W and its expanded H (stored in model H) - when collapsed, frame visual shrinks but items inside should hide
                var fx = f.X; var fy = f.Y; var fw = f.W; var fhExpanded = f.H > 28 ? f.H : 120;
                var ix = vm.Model.X; var iy = vm.Model.Y; var iw = vm.Model.W; var ih = vm.Model.H;
                // overlap test
                if (ix < fx + fw && ix + iw > fx && iy < fy + fhExpanded && iy + ih > fy)
                { hide = true; break; }
            }
            vm.IsHiddenByCollapsedFrame = hide;
        }
    }
'''

if 'UpdateCollapsedFrameVisibility' not in s:
    # insert before ApplyFilters or before last helpers
    if 'private void ApplyFilters' in s:
        s = s.replace('    private void ApplyFilters', method + '\n    private void ApplyFilters')
    else:
        s = s.replace('\n}\n', method + '\n}\n')
    print("method ok")
else:
    print("method skip")

# hook into frame collapse toggle
s = s.replace('''                vm.Model.Collapsed = !vm.IsCollapsed;
                vm.Refresh();
                if (control is FrameControl fc) fc.ApplyState();
                MarkChanged();''',
'''                vm.Model.Collapsed = !vm.IsCollapsed;
                vm.Refresh();
                if (control is FrameControl fc) fc.ApplyState();
                UpdateCollapsedFrameVisibility();
                MarkChanged();''')

# hook into OnItemGeometryChanged
s = s.replace('public void OnItemGeometryChanged() => UpdateLinks();',
'public void OnItemGeometryChanged() { UpdateLinks(); UpdateCollapsedFrameVisibility(); }')

# hook into RefreshVisuals
s = s.replace('''        UpdateLinks();
        ApplySearchClasses();
        if (IsFilterActive) ApplyFilters();''',
'''        UpdateLinks();
        UpdateCollapsedFrameVisibility();
        ApplySearchClasses();
        if (IsFilterActive) ApplyFilters();''')

# hook into SetBoard / after loading items? find where VMs are populated and call it
# after Rebuild or after setting board - search for 'UpdateLinks();' in SetBoard context
# easier: also call at end of RefreshVisuals is done; and in RebuildItems if exists
if 'RebuildFromBoard' in s:
    s = s.replace('UpdateLinks();\n    }', 'UpdateLinks();\n        UpdateCollapsedFrameVisibility();\n    }', 1) # risky, skip

p.write_text(s, encoding="utf-8")
print("canvas ok")
