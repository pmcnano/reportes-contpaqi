using System.Globalization;
using System.Text;
using Reportes.Core;

namespace Reportes.Export;

/// <summary>Label header, rows, then the totals row. Raw values, not display text.</summary>
public static class CsvExporter
{
    // The BOM is what makes Excel on Windows read the file as UTF-8 instead of mangling accents.
    static readonly Encoding Utf8WithBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

    static readonly char[] NeedsQuotes = [',', '"', '\r', '\n'];

    public static byte[] Export(ReportResult result)
    {
        var csv = new StringBuilder();
        AppendLine(csv, result.Columns.Select(c => c.Label));
        foreach (var row in result.Rows) AppendLine(csv, row);
        if (result.TotalsRow is { } totals) AppendLine(csv, totals);

        return [.. Utf8WithBom.GetPreamble(), .. Utf8WithBom.GetBytes(csv.ToString())];
    }

    static void AppendLine(StringBuilder csv, IEnumerable<object?> values) =>
        csv.AppendJoin(',', values.Select(Field)).Append("\r\n");

    static string Field(object? value)
    {
        var text = value switch
        {
            null => "",
            DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            DateTime d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "",
        };
        return text.IndexOfAny(NeedsQuotes) < 0 ? text : $"\"{text.Replace("\"", "\"\"")}\"";
    }
}
