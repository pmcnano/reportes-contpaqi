using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Reportes.Core;

namespace Reportes.App.Controls;

/// <summary>
/// Monthly sales, this year against last. The month in progress is dashed so a partial month
/// doesn't read as a drop; hovering a month shows both years' values.
/// </summary>
public sealed class LineChart : Control
{
    public static readonly StyledProperty<MonthlySales?> DataProperty =
        AvaloniaProperty.Register<LineChart, MonthlySales?>(nameof(Data));

    static readonly string[] Months =
        ["Ene", "Feb", "Mar", "Abr", "May", "Jun", "Jul", "Ago", "Sep", "Oct", "Nov", "Dic"];

    const double Left = 56, Right = 64, Top = 10, Bottom = 26;

    int hovered = -1;

    static LineChart()
    {
        AffectsRender<LineChart>(DataProperty);
        ToolTip.PlacementProperty.OverrideDefaultValue<LineChart>(PlacementMode.Pointer);
    }

    public MonthlySales? Data
    {
        get => GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    Rect Plot => new(Left, Top, Math.Max(Bounds.Width - Left - Right, 1),
        Math.Max(Bounds.Height - Top - Bottom, 1));

    public override void Render(DrawingContext context)
    {
        if (Data is not { } data) return;
        var plot = Plot;
        var (step, top) = Ticks(data);

        double X(int month) => plot.Left + month * plot.Width / 11;
        double Y(decimal value) => plot.Bottom - (double)(value / top) * plot.Height;

        var hairline = new Pen(ChartInk.Grid, 1);
        for (var tick = 0m; tick <= top; tick += step)
        {
            var y = Y(tick);
            context.DrawLine(hairline, new Point(plot.Left, y), new Point(plot.Right, y));
            var label = ChartInk.Measure(
                this, CellFormat.Compact(tick, money: true), 11, ChartInk.Muted);
            context.DrawText(label, new Point(plot.Left - 8 - label.Width, y - label.Height / 2));
        }
        for (var m = 0; m < 12; m++)
        {
            var label = ChartInk.Measure(this, Months[m], 11, ChartInk.Muted);
            context.DrawText(label, new Point(X(m) - label.Width / 2, plot.Bottom + 6));
        }

        if (hovered >= 0)
            context.DrawLine(new Pen(ChartInk.Muted, 1), new Point(X(hovered), plot.Top),
                new Point(X(hovered), plot.Bottom));

        var previous = data.Previous.Select((v, m) => new Point(X(m), Y(v))).ToList();
        DrawLine(context, previous, new Pen(ChartInk.Context, 2, lineCap: PenLineCap.Round,
            lineJoin: PenLineJoin.Round));

        var current = data.Current.TakeWhile(v => v is not null)
            .Select((v, m) => new Point(X(m), Y(v!.Value))).ToList();
        var solid = new Pen(
            ChartInk.Series, 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        if (data.MonthInProgress == current.Count && current.Count >= 2)
        {
            DrawLine(context, current[..^1], solid);
            DrawLine(context, current[^2..], new Pen(ChartInk.Series, 2, new DashStyle([3, 2], 0),
                lineCap: PenLineCap.Round));
        }
        else
        {
            DrawLine(context, current, solid);
        }

        if (current.Count > 0)
        {
            var end = current[^1];
            DrawDot(context, end);
            var value = ChartInk.Measure(this,
                CellFormat.Compact(data.Current[current.Count - 1]!.Value, money: true), 12,
                ChartInk.Text, weight: FontWeight.SemiBold);
            context.DrawText(value, new Point(end.X + 10, end.Y - value.Height / 2));
        }
        if (hovered >= 0)
        {
            DrawDot(context, previous[hovered], ChartInk.Context);
            if (hovered < current.Count) DrawDot(context, current[hovered]);
        }
    }

    static void DrawLine(DrawingContext context, IReadOnlyList<Point> points, Pen pen)
    {
        for (var i = 1; i < points.Count; i++) context.DrawLine(pen, points[i - 1], points[i]);
    }

    // 8px dot with a 2px ring in the surface color, so it stays legible over the lines.
    static void DrawDot(DrawingContext context, Point at, IBrush? brush = null)
    {
        context.DrawEllipse(ChartInk.Surface, null, at, 6, 6);
        context.DrawEllipse(brush ?? ChartInk.Series, null, at, 4, 4);
    }

    // Clean gridline steps (1, 2 or 5 times a power of ten), about four of them.
    static (decimal Step, decimal Top) Ticks(MonthlySales data)
    {
        var max = Math.Max(
            data.Previous.DefaultIfEmpty(0).Max(),
            data.Current.Select(v => v ?? 0).DefaultIfEmpty(0).Max());
        if (max <= 0) return (1, 4);
        var raw = (double)max / 4;
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        var step = (decimal)(new[] { 1d, 2, 5, 10 }.First(f => f * magnitude >= raw) * magnitude);
        return (step, Math.Ceiling(max / step) * step);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (Data is not { } data) return;
        var plot = Plot;
        var x = e.GetPosition(this).X;
        var month = (int)Math.Round((x - plot.Left) / (plot.Width / 11));
        month = x < plot.Left - 20 || x > plot.Right + 20 ? -1 : Math.Clamp(month, 0, 11);
        if (month == hovered) return;
        hovered = month;
        InvalidateVisual();
        ChartInk.ShowTip(this, month < 0 ? null : Tip(data, month));
    }

    static string Tip(MonthlySales data, int month)
    {
        static string Money(decimal v) => "$" + v.ToString("N0", CellFormat.Culture);
        var current = data.Current[month] is { } v ? Money(v) : "—";
        var partial = data.MonthInProgress == month + 1 ? " (mes en curso)" : "";
        return $"{Months[month]}\n{data.Year}: {current}{partial}\n"
            + $"{data.PreviousYear}: {Money(data.Previous[month])}";
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        hovered = -1;
        InvalidateVisual();
        ChartInk.ShowTip(this, null);
    }
}
