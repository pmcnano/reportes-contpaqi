using ClosedXML.Excel;
using Reportes.Core;
using Reportes.Export;

namespace Reportes.Export.Tests;

public class XlsxExporterTests
{
    static readonly ReportResult Result = new(
        [
            new Column("codigo", "Código"),
            new Column("fecha", "Fecha", ColumnFormat.Date),
            new Column("unidades", "Unidades", ColumnFormat.Number),
            new Column("total", "Total", ColumnFormat.Money),
        ],
        [
            ["0521", new DateOnly(2026, 3, 5), 1200m, 1234.5m],
            ["P12", new DateOnly(2026, 3, 6), 2.5m, -10m],
        ],
        ["Total", "", 1202.5m, 1224.5m]);

    static IXLWorksheet Sheet(ReportResult result, string name = "Reporte")
    {
        var workbook = new XLWorkbook(new MemoryStream(XlsxExporter.Export(result, name)));
        return workbook.Worksheet(1);
    }

    [Fact]
    public void WritesABoldHeaderOfColumnLabels()
    {
        var header = Sheet(Result).Row(1);

        Assert.Equal(["Código", "Fecha", "Unidades", "Total"],
            Enumerable.Range(1, 4).Select(i => header.Cell(i).GetString()));
        Assert.True(header.Cell(1).Style.Font.Bold);
    }

    [Fact]
    public void KeepsCodesAsTextSoLeadingZerosSurvive()
    {
        var cell = Sheet(Result).Cell("A2");

        Assert.Equal(XLDataType.Text, cell.DataType);
        Assert.Equal("0521", cell.GetString());
    }

    [Fact]
    public void WritesMoneyAsNumbersWithACurrencyFormat()
    {
        var cell = Sheet(Result).Cell("D2");

        Assert.Equal(1234.5, cell.GetDouble());
        Assert.Equal("$#,##0.00;-$#,##0.00", cell.Style.NumberFormat.Format);
    }

    [Fact]
    public void WritesWholeNumbersWithoutDecimalsAndFractionsWithTwo()
    {
        var sheet = Sheet(Result);

        Assert.Equal(1200, sheet.Cell("C2").GetDouble());
        Assert.Equal("#,##0", sheet.Cell("C2").Style.NumberFormat.Format);
        Assert.Equal("#,##0.00", sheet.Cell("C3").Style.NumberFormat.Format);
    }

    [Fact]
    public void WritesDatesAsDatesDayFirst()
    {
        var cell = Sheet(Result).Cell("B2");

        Assert.Equal(new DateTime(2026, 3, 5), cell.GetDateTime());
        Assert.Equal("dd/mm/yyyy", cell.Style.NumberFormat.Format);
    }

    [Fact]
    public void WritesABoldTotalsRowAfterTheData()
    {
        var totals = Sheet(Result).Row(4);

        Assert.Equal("Total", totals.Cell(1).GetString());
        Assert.Equal(1224.5, totals.Cell(4).GetDouble());
        Assert.True(totals.Cell(4).Style.Font.Bold);
    }

    [Fact]
    public void LeavesNullCellsEmpty()
    {
        var result = Result with { Rows = [["X", null, null, null]], TotalsRow = null };

        Assert.True(Sheet(result).Cell("D2").IsEmpty());
    }

    [Fact]
    public void MakesTheSheetNameValidForExcel()
    {
        var sheet = Sheet(Result, "Unidades x Cliente: [Norte/Centro] * más de 31");

        Assert.Equal("Unidades x Cliente   Norte Cent", sheet.Name);
    }
}
