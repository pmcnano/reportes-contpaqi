using Reportes.Core;
using Reportes.Export;

namespace Reportes.Export.Tests;

public class ExportFileTests
{
    static readonly FilterParams Filters = FilterParams.Default(new DateOnly(2026, 12, 5));

    [Fact]
    public void NamesTheFileAfterTheReportAndDateRange() =>
        Assert.Equal(
            "reporte_de_ventas-20260101-20261205.xlsx",
            ExportFile.Name("reporte_de_ventas", Filters, "xlsx"));

    [Fact]
    public void NamesTheFileAfterTheYearWhenTheReportUsesOne() =>
        Assert.Equal(
            "unidades_por_cliente_por_mes-2025.csv",
            ExportFile.Name("unidades_por_cliente_por_mes", Filters with { Year = 2025 }, "csv"));
}
