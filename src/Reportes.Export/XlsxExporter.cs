using ClosedXML.Excel;
using Reportes.Core;

namespace Reportes.Export;

/// <summary>One sheet: bold header, rows, bold totals row, with real number formats.</summary>
public static class XlsxExporter
{
    const string MoneyFormat = "$#,##0.00;-$#,##0.00";

    public static byte[] Export(ReportResult result, string sheetName)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet(SafeSheetName(sheetName));

        var header = result.Columns.Select(c => (object?)c.Label).ToArray();
        WriteRow(sheet, 1, result.Columns, header).Style.Font.Bold = true;

        var rowNumber = 2;
        foreach (var row in result.Rows) WriteRow(sheet, rowNumber++, result.Columns, row);
        if (result.TotalsRow is { } totals)
            WriteRow(sheet, rowNumber, result.Columns, totals).Style.Font.Bold = true;

        sheet.SheetView.FreezeRows(1);
        sheet.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    static IXLRangeRow WriteRow(
        IXLWorksheet sheet, int rowNumber, IReadOnlyList<Column> columns, object?[] values)
    {
        for (var i = 0; i < values.Length; i++)
            WriteCell(sheet.Cell(rowNumber, i + 1), values[i], columns[i].Format);
        return sheet.Range(rowNumber, 1, rowNumber, Math.Max(values.Length, 1)).FirstRow();
    }

    static void WriteCell(IXLCell cell, object? value, ColumnFormat format)
    {
        switch (value)
        {
            case null:
                return;
            case decimal d:
                cell.Value = d;
                cell.Style.NumberFormat.Format = format == ColumnFormat.Money ? MoneyFormat
                    : d == decimal.Truncate(d) ? "#,##0" : "#,##0.00";
                return;
            case DateOnly d:
                cell.Value = d.ToDateTime(TimeOnly.MinValue);
                cell.Style.NumberFormat.Format = "dd/mm/yyyy";
                return;
            case DateTime d:
                cell.Value = d;
                cell.Style.NumberFormat.Format = "dd/mm/yyyy";
                return;
            default:
                cell.Value = value.ToString();
                return;
        }
    }

    // Excel caps sheet names at 31 characters and forbids []/\?*:
    static string SafeSheetName(string name)
    {
        var cleaned = string.Concat(name.Select(c => "[]/\\?*:".Contains(c) ? ' ' : c));
        cleaned = cleaned[..Math.Min(cleaned.Length, 31)];
        return string.IsNullOrWhiteSpace(cleaned) ? "Reporte" : cleaned;
    }
}
