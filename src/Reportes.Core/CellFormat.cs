using System.Globalization;

namespace Reportes.Core;

/// <summary>How cells read on screen, in es-MX: "$1,234.50", "1,234.5", "05/03/2026".</summary>
public static class CellFormat
{
    public static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-MX");

    static readonly string[] SpanishMonths =
        ["Ene", "Feb", "Mar", "Abr", "May", "Jun", "Jul", "Ago", "Sep", "Oct", "Nov", "Dic"];

    public static string Display(object? value, ColumnFormat format) => (value, format) switch
    {
        (null, _) => "",
        (decimal d, ColumnFormat.Money) => Money(d),
        (decimal d, ColumnFormat.Number) => d.ToString("#,##0.##########", Culture),
        (DateOnly d, ColumnFormat.Date) => d.ToString("dd/MM/yyyy", Culture),
        (DateTime d, ColumnFormat.Date) => d.ToString("dd/MM/yyyy", Culture),
        _ => Convert.ToString(value, Culture) ?? "",
    };

    /// <summary>Like Display, but zero amounts read "–" so the real values stand out.</summary>
    public static string Grid(object? value, ColumnFormat format) =>
        value is 0m && format is ColumnFormat.Money or ColumnFormat.Number
            ? "–"
            : Display(value, format);

    // Built by hand rather than with "C2": the culture's currency pattern varies by OS and ICU.
    static string Money(decimal value) =>
        (value < 0 ? "-$" : "$") + Math.Abs(value).ToString("#,##0.00", Culture);

    /// <summary>Short figures for chart axes: 950, 12.9K, $41.7M.</summary>
    public static string Compact(decimal value, bool money)
    {
        var abs = Math.Abs(value);
        var text = abs >= 1_000_000 ? (abs / 1_000_000).ToString("0.#", Culture) + "M"
            : abs >= 1_000 ? (abs / 1_000).ToString("0.#", Culture) + "K"
            : abs.ToString("0", Culture);
        return (value < 0 ? "-" : "") + (money ? "$" : "") + text;
    }

    public static string MonthLabel(DateOnly month) =>
        $"{SpanishMonths[month.Month - 1]} {month.Year}";
}
