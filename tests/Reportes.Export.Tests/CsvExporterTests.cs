using System.Text;
using Reportes.Core;
using Reportes.Export;

namespace Reportes.Export.Tests;

public class CsvExporterTests
{
    static readonly Column[] Columns =
    [
        new("cliente", "Cliente"),
        new("fecha", "Fecha", ColumnFormat.Date),
        new("total", "Total", ColumnFormat.Money),
    ];

    static string Csv(ReportResult result) => Encoding.UTF8.GetString(CsvExporter.Export(result));

    [Fact]
    public void StartsWithAUtf8ByteOrderMarkSoExcelReadsAccents()
    {
        var bytes = CsvExporter.Export(new ReportResult(Columns, []));

        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
    }

    [Fact]
    public void WritesTheHeaderRowsAndTotalsRow()
    {
        var result = new ReportResult(
            Columns,
            [["Panadería Núñez", new DateOnly(2026, 3, 5), 1234.5m]],
            ["Total", "", 1234.5m]);

        Assert.Equal(
            "﻿Cliente,Fecha,Total\r\nPanadería Núñez,2026-03-05,1234.5\r\nTotal,,1234.5\r\n",
            Csv(result));
    }

    [Fact]
    public void OmitsTheTotalsRowWhenThereIsNone()
    {
        var result = new ReportResult(Columns, [["ACME", null, 1m]]);

        Assert.Equal("﻿Cliente,Fecha,Total\r\nACME,,1\r\n", Csv(result));
    }

    [Fact]
    public void QuotesFieldsWithCommasQuotesOrLineBreaks()
    {
        var result = new ReportResult(
            [new Column("a", "A"), new Column("b", "B"), new Column("c", "C")],
            [["ACME, S.A.", "El \"Güero\"", "dos\nlíneas"]]);

        Assert.Equal(
            "﻿A,B,C\r\n\"ACME, S.A.\",\"El \"\"Güero\"\"\",\"dos\nlíneas\"\r\n",
            Csv(result));
    }
}
