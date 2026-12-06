using Reportes.Core;
using Reportes.Core.Reports;

namespace Reportes.Core.Tests;

static class Reports
{
    public static readonly CompanyConfig Config = new(
        SalesConcepts: [22], DetailConcepts: [22, 41], NegativeConcepts: [41],
        PurchaseConcepts: [19], Branches: [new Branch(3, "SUR")]);

    public static readonly FilterParams Filters = FilterParams.Default(new DateOnly(2026, 3, 31));

    public static Task<ReportResult> Run(
        Report report, FakeQueryRunner db, FilterParams? filters = null) =>
        report.RunAsync(db, Config, filters ?? Filters, CancellationToken.None);

    public static string[] Labels(ReportResult result) =>
        result.Columns.Select(c => c.Label).ToArray();
}

public class ReporteDeComprasTests
{
    static Dictionary<string, object?> Purchase(decimal units, decimal amount) => new()
    {
        ["CCODIGOPRODUCTO"] = "PR103", ["CNOMBREPRODUCTO"] = "FILTROS",
        ["CCODIGOCLIENTE"] = "P12", ["CRAZONSOCIAL"] = "PROVEEDOR SA",
        ["CFECHA"] = new DateTime(2026, 1, 6), ["FOLIO_SERIE"] = "501 A",
        ["CDIASCREDITOPROVEEDOR"] = 30m, ["CCODIGOALMACEN"] = "1",
        ["CNOMBREALMACEN"] = "NORTE", ["CNOMBRECONCEPTO"] = "Compra",
        ["CNOMBREMONEDA"] = "Peso Mexicano", ["CPRECIO"] = 10m,
        ["CUNIDADES"] = units, ["CDESCUENTO1"] = 0m, ["CNETO"] = amount,
    };

    [Fact]
    public async Task QueriesTheCompanysPurchaseConceptsWithoutCancelledDocuments()
    {
        var db = new FakeQueryRunner(Purchase(5, 50));

        await Reports.Run(new ReporteDeCompras(), db);

        Assert.Contains("d.CIDCONCEPTODOCUMENTO IN (@conceptos)", db.Sql);
        Assert.Contains("d.CCANCELADO = 0", db.Sql);
        Assert.Equal([19], (IEnumerable<int>)db.Parameters!["conceptos"]!);
    }

    [Fact]
    public async Task FiltersBySupplierCodeAndBranch()
    {
        var db = new FakeQueryRunner();

        await Reports.Run(
            new ReporteDeCompras(), db,
            Reports.Filters with { SupplierCode = "P12", BranchId = 1 });

        Assert.Contains("c.CCODIGOCLIENTE = @proveedor_codigo", db.Sql);
        Assert.Equal("P12", db.Parameters!["proveedor_codigo"]);
        Assert.Equal(1, db.Parameters["sucursal"]);
    }

    [Fact]
    public async Task MapsRowsAndTotalsQuantityDiscountAndAmount()
    {
        var result = await Reports.Run(
            new ReporteDeCompras(), new FakeQueryRunner(Purchase(5, 50), Purchase(2, 20.005m)));

        Assert.Equal("Código Proveedor", Reports.Labels(result)[2]);
        Assert.Equal("PR103", result.Rows[0][0]);
        Assert.Equal(["Total", 7m, 0m, 70.01m], [result.TotalsRow![0], .. result.TotalsRow[^3..]]);
    }
}

public class VentasPorClientePorMesTests
{
    static Dictionary<string, object?> Row(string name, string code, int month, decimal amount) =>
        new()
        {
            ["CRAZONSOCIAL"] = name, ["CCODIGOCLIENTE"] = code,
            ["MONTH_START"] = new DateTime(2026, month, 1), ["IMPORTE"] = amount,
        };

    [Fact]
    public async Task UsesSalesConceptsAndFiltersBranchesThroughTheDocumentsLines()
    {
        var db = new FakeQueryRunner();

        await Reports.Run(new VentasPorClientePorMes(), db);

        Assert.Equal([22], (IEnumerable<int>)db.Parameters!["conceptos"]!);
        Assert.Contains("d.CCANCELADO = 0", db.Sql);
        Assert.Contains(
            "WHERE m.CIDDOCUMENTO = d.CIDDOCUMENTO AND m.CIDALMACEN = @sucursal", db.Sql);
    }

    [Fact]
    public async Task PivotsMonthsIntoMoneyColumnsWithSpanishLabels()
    {
        var result = await Reports.Run(
            new VentasPorClientePorMes(),
            new FakeQueryRunner(Row("ACME", "C1", 1, 100), Row("ACME", "C1", 3, 50)));

        Assert.Equal(
            ["Cliente", "Código", "Ene 2026", "Mar 2026", "Total"], Reports.Labels(result));
        Assert.Equal(ColumnFormat.Money, result.Columns[2].Format);
        Assert.Equal(["ACME", "C1", 100m, 50m, 150m], result.Rows[0]);
        Assert.Equal(["Total", "", 100m, 50m, 150m], result.TotalsRow);
    }

    [Fact]
    public async Task KeepsCustomersWhoShareANameOnSeparateRows()
    {
        var result = await Reports.Run(
            new VentasPorClientePorMes(),
            new FakeQueryRunner(Row("ACME", "C1", 1, 100), Row("ACME", "C2", 1, 7)));

        Assert.Equal(2, result.Rows.Count);
    }
}

public class VentasPorProductoPorMesTests
{
    [Fact]
    public async Task PivotsProductsByMonthAsMoneyAndFiltersByProductAndCustomer()
    {
        var db = new FakeQueryRunner(new Dictionary<string, object?>
        {
            ["CNOMBREPRODUCTO"] = "FILTROS", ["CCODIGOPRODUCTO"] = "PR103",
            ["MONTH_START"] = new DateTime(2026, 2, 1), ["IMPORTE"] = 3350m,
        });

        var result = await Reports.Run(
            new VentasPorProductoPorMes(), db,
            Reports.Filters with { Product = "FIL", Customer = "AC" });

        Assert.Equal(["Producto", "Código", "Feb 2026", "Total"], Reports.Labels(result));
        Assert.Equal(ColumnFormat.Money, result.Columns[2].Format);
        Assert.Equal("FIL", db.Parameters!["producto"]);
        Assert.Equal("AC", db.Parameters["cliente"]);
        Assert.Equal(ReportCategory.Analysis, new VentasPorProductoPorMes().Category);
    }
}

public class UnidadesPorClientePorMesTests
{
    static Dictionary<string, object?> Row(int month, decimal units) => new()
    {
        ["CNOMBREPRODUCTO"] = "FILTROS", ["CCODIGOPRODUCTO"] = "PR103",
        ["MONTH_START"] = new DateTime(2025, month, 1), ["UNIDADES"] = units,
    };

    static readonly FilterParams ForCustomer =
        Reports.Filters with { CustomerCode = "C019", Year = 2025 };

    [Fact]
    public async Task IsEmptyUntilACustomerIsChosen()
    {
        var db = new FakeQueryRunner(Row(1, 5));

        var result = await Reports.Run(new UnidadesPorClientePorMes(), db);

        Assert.Empty(result.Columns);
        Assert.Empty(result.Rows);
        Assert.Null(db.Sql);
    }

    [Fact]
    public async Task FiltersByCustomerCodeAndYear()
    {
        var db = new FakeQueryRunner(Row(1, 5));

        await Reports.Run(new UnidadesPorClientePorMes(), db, ForCustomer);

        Assert.Contains("cl.CCODIGOCLIENTE = @cliente_codigo", db.Sql);
        Assert.Equal("C019", db.Parameters!["cliente_codigo"]);
        Assert.Equal(2025, db.Parameters["anio"]);
    }

    [Fact]
    public async Task AlwaysShowsAllTwelveMonthsWithZerosForEmptyOnes()
    {
        var result = await Reports.Run(
            new UnidadesPorClientePorMes(), new FakeQueryRunner(Row(1, 5), Row(3, 2)), ForCustomer);

        Assert.Equal(
            ["Producto", "Código", "Ene", "Feb", "Mar", "Abr", "May", "Jun", "Jul", "Ago", "Sep",
             "Oct", "Nov", "Dic", "Total"],
            Reports.Labels(result));
        Assert.Equal(["FILTROS", "PR103", 5m, 0m, 2m], result.Rows[0][..5]);
        Assert.Equal(7m, result.Rows[0][^1]);
        Assert.Equal(7m, result.TotalsRow![^1]);
    }

    [Fact]
    public async Task UsesTheEndDatesYearWhenNoYearIsChosen()
    {
        var db = new FakeQueryRunner();

        await Reports.Run(
            new UnidadesPorClientePorMes(), db, Reports.Filters with { CustomerCode = "C019" });

        Assert.Equal(2026, db.Parameters!["anio"]);
    }
}

public class UnidadesPorClientePorAnioTests
{
    [Fact]
    public async Task PivotsTheCustomersProductsByYear()
    {
        var db = new FakeQueryRunner(
            new Dictionary<string, object?>
            {
                ["CNOMBREPRODUCTO"] = "FILTROS", ["CCODIGOPRODUCTO"] = "PR103",
                ["ANIO"] = 2024m, ["UNIDADES"] = 5m,
            },
            new Dictionary<string, object?>
            {
                ["CNOMBREPRODUCTO"] = "FILTROS", ["CCODIGOPRODUCTO"] = "PR103",
                ["ANIO"] = 2025m, ["UNIDADES"] = 7m,
            });

        var result = await Reports.Run(
            new UnidadesPorClientePorAnio(), db, Reports.Filters with { CustomerCode = "C019" });

        Assert.Equal(["Producto", "Código", "2024", "2025", "Total"], Reports.Labels(result));
        Assert.Equal(["FILTROS", "PR103", 5m, 7m, 12m], result.Rows[0]);
        Assert.Equal("C019", db.Parameters!["cliente_codigo"]);
    }

    [Fact]
    public async Task IsEmptyUntilACustomerIsChosen()
    {
        var result = await Reports.Run(new UnidadesPorClientePorAnio(), new FakeQueryRunner());

        Assert.Empty(result.Rows);
    }
}

public class TopClientesTests
{
    [Fact]
    public async Task RanksTheTopTwentyCustomersWithoutTotals()
    {
        var db = new FakeQueryRunner(
            new Dictionary<string, object?>
            {
                ["CRAZONSOCIAL"] = "ACME", ["CCODIGOCLIENTE"] = "C1", ["IMPORTE"] = 900m,
            },
            new Dictionary<string, object?>
            {
                ["CRAZONSOCIAL"] = "BETA", ["CCODIGOCLIENTE"] = "C2", ["IMPORTE"] = 100m,
            });

        var result = await Reports.Run(new TopClientes(), db);

        Assert.Contains("SELECT TOP 20", db.Sql);
        Assert.Contains("c.CTIPOCLIENTE IN (1, 3)", db.Sql);
        Assert.Equal(["#", "Cliente", "Código", "Importe"], Reports.Labels(result));
        Assert.Equal(ColumnFormat.Money, result.Columns[3].Format);
        Assert.Equal([1m, "ACME", "C1", 900m], result.Rows[0]);
        Assert.Equal(2m, result.Rows[1][0]);
        Assert.Null(result.TotalsRow);
    }
}

public class TopProductosTests
{
    [Fact]
    public async Task RanksTheTopTwentyProductsByUnits()
    {
        var db = new FakeQueryRunner(new Dictionary<string, object?>
        {
            ["CNOMBREPRODUCTO"] = "FILTROS", ["CCODIGOPRODUCTO"] = "PR103",
            ["UNIDADES"] = 50m, ["IMPORTE"] = 3350m,
        });

        var result = await Reports.Run(
            new TopProductos(), db, Reports.Filters with { Customer = "AC" });

        Assert.Contains("ORDER BY SUM(m.CUNIDADES) DESC", db.Sql);
        Assert.Equal(["#", "Producto", "Código", "Unidades", "Importe"], Reports.Labels(result));
        Assert.Equal([1m, "FILTROS", "PR103", 50m, 3350m], result.Rows[0]);
        Assert.Equal("AC", db.Parameters!["cliente"]);
        Assert.Null(result.TotalsRow);
    }
}
