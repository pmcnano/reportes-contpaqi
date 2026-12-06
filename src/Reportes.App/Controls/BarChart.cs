using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Reportes.Core;

namespace Reportes.App.Controls;

/// <summary>Ranked horizontal bars: name, bar, value at the tip; hover shows it all.</summary>
public sealed class BarChart : Control
{
    public static readonly StyledProperty<IReadOnlyList<RankedItem>?> ItemsProperty =
        AvaloniaProperty.Register<BarChart, IReadOnlyList<RankedItem>?>(nameof(Items));

    public static readonly StyledProperty<bool> MoneyProperty =
        AvaloniaProperty.Register<BarChart, bool>(nameof(Money));

    const double RowHeight = 30, BarThickness = 18, Radius = 4, LabelShare = 0.44;

    int hovered = -1;

    static BarChart()
    {
        AffectsMeasure<BarChart>(ItemsProperty);
        AffectsRender<BarChart>(ItemsProperty, MoneyProperty);
        ToolTip.PlacementProperty.OverrideDefaultValue<BarChart>(PlacementMode.Pointer);
    }

    public IReadOnlyList<RankedItem>? Items
    {
        get => GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    public bool Money
    {
        get => GetValue(MoneyProperty);
        set => SetValue(MoneyProperty, value);
    }

    string Format(decimal value) =>
        (Money ? "$" : "") + value.ToString("N0", CellFormat.Culture);

    protected override Size MeasureOverride(Size available) =>
        new(double.IsInfinity(available.Width) ? 400 : available.Width,
            Math.Max(1, Items?.Count ?? 0) * RowHeight);

    public override void Render(DrawingContext context)
    {
        if (Items is not { Count: > 0 } items) return;

        var labelWidth = Bounds.Width * LabelShare;
        var values = items.Select(i => ChartInk.Measure(this, Format(i.Value), 12, ChartInk.Text))
            .ToList();
        var barArea = Bounds.Width - labelWidth - 12 - values.Max(v => v.Width);
        var max = Math.Max(items.Max(i => i.Value), 1);

        for (var i = 0; i < items.Count; i++)
        {
            var top = i * RowHeight;
            var label = ChartInk.Measure(
                this, items[i].Label, 12, ChartInk.Text, Math.Max(labelWidth - 12, 1));
            context.DrawText(label, new Point(0, top + (RowHeight - label.Height) / 2));

            var x = labelWidth;
            var width = Math.Max((double)(items[i].Value / max) * barArea, 2);
            var y = top + (RowHeight - BarThickness) / 2;
            context.DrawGeometry(
                i == hovered ? ChartInk.SeriesHover : ChartInk.Series, null,
                RoundedEnd(new Rect(x, y, width, BarThickness)));
            var valueTop = top + (RowHeight - values[i].Height) / 2;
            context.DrawText(values[i], new Point(x + width + 6, valueTop));
        }
    }

    // Square at the baseline, 4px rounded at the data end.
    static Geometry RoundedEnd(Rect bar)
    {
        var r = Math.Min(Radius, bar.Width / 2);
        var geometry = new StreamGeometry();
        using var g = geometry.Open();
        g.BeginFigure(bar.TopLeft, true);
        g.LineTo(new Point(bar.Right - r, bar.Top));
        var corner = new Size(r, r);
        g.ArcTo(new Point(bar.Right, bar.Top + r), corner, 0, false, SweepDirection.Clockwise);
        g.LineTo(new Point(bar.Right, bar.Bottom - r));
        g.ArcTo(new Point(bar.Right - r, bar.Bottom), corner, 0, false, SweepDirection.Clockwise);
        g.LineTo(bar.BottomLeft);
        g.EndFigure(true);
        return geometry;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var index = (int)(e.GetPosition(this).Y / RowHeight);
        if (Items is not { } items || index == hovered) return;
        hovered = index < items.Count ? index : -1;
        InvalidateVisual();
        ChartInk.ShowTip(
            this, hovered < 0 ? null : $"{items[hovered].Label}\n{Format(items[hovered].Value)}");
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        hovered = -1;
        InvalidateVisual();
        ChartInk.ShowTip(this, null);
    }
}
