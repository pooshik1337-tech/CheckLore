using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using CheckLore.Core.Models;

namespace CheckLore.App.Views;

public sealed class LinksLayer : Control
{
    private IReadOnlyList<CardItem> _items = new List<CardItem>();
    private IReadOnlyList<CardLink> _links = new List<CardLink>();
    private string _color = "#4c8dff";
    private double _dashOffset;
    private readonly DispatcherTimer _animTimer;

    public LinksLayer()
    {
        _animTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
        _animTimer.Tick += (_, _) =>
        {
            _dashOffset = (_dashOffset - 1 + 12) % 12;
            InvalidateVisual();
        };
        DetachedFromVisualTree += (_, _) => _animTimer.Stop();
    }

    public void Update(IReadOnlyList<CardItem> items, IReadOnlyList<CardLink> links, string color)
    {
        _items = items;
        _links = links;
        _color = color;
        if (_links.Count > 0)
        {
            if (!_animTimer.IsEnabled) _animTimer.Start();
        }
        else
        {
            _animTimer.Stop();
            _dashOffset = 0;
        }
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        IBrush brush;
        try { brush = Brush.Parse(_color); } catch { brush = Brushes.DodgerBlue; }
        var pen = new Pen(brush, 1.5)
        {
            DashStyle = new DashStyle(new double[] { 6, 6 }, _dashOffset),
        };

        foreach (var link in _links)
        {
            var from = _items.FirstOrDefault(i => i.Id == link.From);
            var to = _items.FirstOrDefault(i => i.Id == link.To);
            if (from == null || to == null) continue;
            if (from.Type == "frame" || from.Type == "folder" || to.Type == "frame" || to.Type == "folder") continue;
            if (!string.IsNullOrWhiteSpace(from.FolderId) || !string.IsNullOrWhiteSpace(to.FolderId)) continue;

            var pa = EdgePoint(from, to);
            var pb = EdgePoint(to, from);
            context.DrawLine(pen, pa, pb);
        }
    }

    private static Point EdgePoint(CardItem from, CardItem to)
    {
        var cx1 = from.X + from.W / 2;
        var cy1 = from.Y + from.H / 2;
        var cx2 = to.X + to.W / 2;
        var cy2 = to.Y + to.H / 2;
        var dx = cx2 - cx1;
        var dy = cy2 - cy1;
        if (dx == 0 && dy == 0) return new Point(cx1, cy1);

        var tx = dx != 0 ? (from.W / 2) / Math.Abs(dx) : double.PositiveInfinity;
        var ty = dy != 0 ? (from.H / 2) / Math.Abs(dy) : double.PositiveInfinity;
        var t = Math.Min(tx, ty);

        return new Point(cx1 + dx * t, cy1 + dy * t);
    }
}
