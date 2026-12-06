using Reportes.Core;
using Reportes.Core.Reports;

namespace Reportes.Core.Tests;

sealed class FakeQueryRunner(params IReadOnlyDictionary<string, object?>[] rows) : IQueryRunner
{
    public string? Sql { get; private set; }
    public IReadOnlyDictionary<string, object?>? Parameters { get; private set; }

    public Task<IReadOnlyList<IReadOnlyDictionary<string, object?>>> QueryAsync(
        string sql, IReadOnlyDictionary<string, object?> parameters, CancellationToken ct)
    {
        (Sql, Parameters) = (sql, parameters);
        return Task.FromResult<IReadOnlyList<IReadOnlyDictionary<string, object?>>>(rows);
    }
}

public class ReporteDeVentasTests
{
    const int InvoiceConcept = 22, ReturnConcept = 41;

    static readonly CompanyConfig Config = new(
        SalesConcepts: [InvoiceConcept],
        DetailConcepts: [InvoiceConcept, ReturnConcept],
        NegativeConcepts: [ReturnConcept],
        PurchaseConcepts: [],
        Branches: [new Branch(3, "SUR")]);

    static readonly FilterParams Filters = FilterParams.Default(new DateOnly(2026, 1, 31));

    static Dictionary<string, object?> Invoice() => new()
    {
        ["CCODIGOPRODUCTO"] = "PR103", ["CNOMBREPRODUCTO"] = "FILTROS",
        ["CCODIGOCLIENTE"] = "C019", ["CRAZONSOCIAL"] = "ABARROTES LA ESPERANZA",
        ["CFECHA"] = new DateTime(2026, 1, 6), ["FOLIO_SERIE"] = "1001 A",
        ["CDIASCREDITOCLIENTE"] = 30m, ["CCODIGOALMACEN"] = "2",
        ["CNOMBREALMACEN"] = "SUR", ["CNOMBRECONCEPTO"] = "FACTURA NORTE",
        ["CNOMBREMONEDA"] = "Peso Mexicano", ["CPRECIO"] = 670m,
        ["CUNIDADES"] = 5m, ["CDESCUENTO1"] = 0m, ["CNETO"] = 3350m,
        ["CIDCONCEPTODOCUMENTO"] = (decimal)InvoiceConcept,
    };

    static Dictionary<string, object?> Return() => new(Invoice())
    {
        ["CNOMBRECONCEPTO"] = "DEVOLUCION NORTE",
        ["CUNIDADES"] = 1m, ["CNETO"] = 670m,
        ["CIDCONCEPTODOCUMENTO"] = (decimal)ReturnConcept,
    };

    static Task<ReportResult> Run(FakeQueryRunner db, FilterParams? filters = null) =>
        new ReporteDeVentas().RunAsync(db, Config, filters ?? Filters, CancellationToken.None);

    [Fact]
    public async Task ExcludesCancelledDocuments()
    {
        var db = new FakeQueryRunner(Invoice());

        await Run(db);

        Assert.Contains("d.CCANCELADO = 0", db.Sql);
    }

    // SQL Server returns one invoice's lines in no fixed order; exports would differ per run.
    [Fact]
    public async Task OrdersLinesOfTheSameInvoiceTheWayTheyWereEntered()
    {
        var db = new FakeQueryRunner(Invoice());

        await Run(db);

        Assert.EndsWith(
            "ORDER BY m.CFECHA DESC, d.CFOLIO DESC, d.CIDDOCUMENTO DESC, m.CIDMOVIMIENTO",
            db.Sql!.TrimEnd());
    }

    [Fact]
    public async Task UsesTheCompanysDetailConcepts()
    {
        var db = new FakeQueryRunner(Invoice());

        await Run(db);

        Assert.Contains("d.CIDCONCEPTODOCUMENTO IN (@conceptos)", db.Sql);
        var concepts = (IEnumerable<int>)db.Parameters!["conceptos"]!;
        Assert.Equal([InvoiceConcept, ReturnConcept], concepts);
    }

    [Fact]
    public async Task PassesTheDateRangeCustomerAndBranch()
    {
        var db = new FakeQueryRunner(Invoice());

        await Run(db, Filters with { Customer = "DIVISION", BranchId = 3 });

        Assert.Equal(new DateTime(2026, 1, 1), db.Parameters!["desde"]);
        Assert.Equal(new DateTime(2026, 1, 31), db.Parameters["hasta"]);
        Assert.Equal("DIVISION", db.Parameters["cliente"]);
        Assert.Equal(3, db.Parameters["sucursal"]);
    }

    [Fact]
    public async Task UnsetFiltersAreNull()
    {
        var db = new FakeQueryRunner(Invoice());

        await Run(db);

        Assert.Null(db.Parameters!["cliente"]);
        Assert.Null(db.Parameters["sucursal"]);
    }

    [Fact]
    public async Task ListsProductCustomerAndDateFirst()
    {
        var result = await Run(new FakeQueryRunner(Invoice()));

        Assert.Equal(
            ["Código Producto", "Nombre Producto", "Código Cliente", "Razón Social", "Fecha"],
            result.Columns.Take(5).Select(c => c.Label));
        Assert.Equal(15, result.Columns.Count);
    }

    [Fact]
    public async Task MapsRowsToTheColumnOrder()
    {
        var result = await Run(new FakeQueryRunner(Invoice()));

        var row = Assert.Single(result.Rows);
        Assert.Equal("PR103", row[0]);
        Assert.Equal(new DateTime(2026, 1, 6), row[4]);
        Assert.Equal(3350m, row[^1]);
    }

    [Fact]
    public async Task TotalsQuantityDiscountAndAmountOnly()
    {
        var totals = (await Run(new FakeQueryRunner(Invoice()))).TotalsRow!;

        Assert.Equal("Total", totals[0]);
        Assert.Equal([5m, 0m, 3350m], totals[^3..]);
        Assert.Null(totals[11]);
    }

    [Fact]
    public async Task ReturnsShowQuantityDiscountAndAmountNegativeButKeepThePrice()
    {
        var withDiscount = new Dictionary<string, object?>(Return()) { ["CDESCUENTO1"] = 10m };

        var result = await Run(new FakeQueryRunner(Invoice(), withDiscount));

        Assert.Equal([670m, -1m, -10m, -670m], result.Rows[1][^4..]);
    }

    [Fact]
    public async Task ReturnsNetOutOfTheTotals()
    {
        var result = await Run(new FakeQueryRunner(Invoice(), Return()));

        Assert.Equal([4m, 0m, 2680m], result.TotalsRow![^3..]);
        Assert.Equal(2680m, result.Rows.Sum(r => (decimal)r[^1]!));
    }

    [Fact]
    public async Task TotalsRoundToCents()
    {
        var a = new Dictionary<string, object?>(Invoice()) { ["CNETO"] = 0.104m };
        var b = new Dictionary<string, object?>(Invoice()) { ["CNETO"] = 0.001m };

        var result = await Run(new FakeQueryRunner(a, b));

        Assert.Equal(0.11m, result.TotalsRow![^1]);
    }
}
