import pathlib
p = pathlib.Path(r"S:\CheckLore\CheckLore.App\Views\BoardCanvas.axaml.cs")
s = p.read_text(encoding="utf-8")

method = r'''
    private void UpdateCollapsedFrameVisibility()
    {
        if (_board == null) return;
        var collapsed = _board.Items.Where(i => i.IsFrame && i.Collapsed == true).ToList();
        foreach (var vm in _vms)
        {
            if (vm.Model.IsFrame) { vm.IsHiddenByCollapsedFrame = false; continue; }
            bool hide = false;
            foreach (var f in collapsed)
            {
                var fhExpanded = f.H > 28 ? f.H : 120;
                if (vm.Model.X < f.X + f.W && vm.Model.X + vm.Model.W > f.X &&
                    vm.Model.Y < f.Y + fhExpanded && vm.Model.Y + vm.Model.H > f.Y)
                { hide = true; break; }
            }
            vm.IsHiddenByCollapsedFrame = hide;
        }
    }
'''

if 'private void UpdateCollapsedFrameVisibility()' in s:
    print('exists')
else:
    if 'public void OnItemGeometryChanged()' in s:
        s = s.replace('public void OnItemGeometryChanged()', method + '\n    public void OnItemGeometryChanged()')
        print('added')
    else:
        print('anchor not found')
        # add before ApplyTransform
        s = s.replace('private void ApplyTransform()', method + '\n    private void ApplyTransform()')
        print('added fallback')
p.write_text(s, encoding="utf-8")
