using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Reportes.App.Controls;

/// <summary>Chart colors and text, shared by the dashboard charts.</summary>
static class ChartInk
{
    // Validated with the dataviz palette checker: blue for this year, gray for context.
    public static readonly IBrush Series = new SolidColorBrush(Color.Parse("#257DE0"));
    public static readonly IBrush SeriesHover = new SolidColorBrush(Color.Parse("#1A64B8"));
    public static readonly IBrush Context = new SolidColorBrush(Color.Parse("#98A2B3"));
    public static readonly IBrush Grid = new SolidColorBrush(Color.Parse("#EAECF0"));
    public static readonly IBrush Text = new SolidColorBrush(Color.Parse("#101828"));
    public static readonly IBrush Muted = new SolidColorBrush(Color.Parse("#667085"));
    public static readonly IBrush Surface = Brushes.White;

    public static FormattedText Measure(
        Control owner, string text, double size, IBrush brush,
        double maxWidth = double.PositiveInfinity, FontWeight weight = FontWeight.Normal) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface(owner.GetValue(TextElement.FontFamilyProperty), weight: weight), size,
            brush)
        {
            MaxTextWidth = maxWidth,
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
        };

    public static void ShowTip(Control owner, string? text)
    {
        ToolTip.SetTip(owner, text);
        ToolTip.SetIsOpen(owner, text is not null);
    }
}
