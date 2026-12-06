using Reportes.Core;
using Reportes.Core.Reports;

namespace Reportes.Core.Tests;

/// <summary>Answers each query in turn, for reports that run more than one.</summary>
sealed class ScriptedQueryRunner(params IReadOnlyDictionary<string, object?>[][] responses)
    : IQueryRunner
{
    int next;
    public List<(string Sql, IReadOnlyDictionary<string, object?> Parameters)> Queries { get; } =
        [];

    public Task<IReadOnlyList<IReadOnlyDictionary<string, object?>>> QueryAsync(
        string sql, IReadOnlyDictionary<string, object?> parameters, CancellationToken ct)
    {
        Queries.Add((sql, parameters));
        return Task.FromResult<IReadOnlyList<IReadOnlyDictionary<string, object?>>>(
            responses[next++]);
    }
}

static class Stock
{
    public static readonly CompanyConfig Config = new(
        SalesConcepts: [22], DetailConcepts: [22], NegativeConcepts: [], PurchaseConcepts: [19],
        Branches: [new Branch(1, "NORTE"), new Branch(3, "SUR")]);

    public static readonly FilterParams Filters = FilterParams.Default(new DateOnly(2026, 3, 15));

    public static Dictionary<string, object?> Row(
        string code, string name, int warehouse, decimal units, decimal inUnits = 0,
        decimal inCost = 0) => new()
    {
        ["CODIGO"] = code, ["PRODUCTO"] = name, ["CIDALMACEN"] = (decimal)warehouse,
        ["EXISTENCIA"] = units, ["ENT_UNID"] = inUnits, ["ENT_COSTO"] = inCost,
    };
}

public class ExistenciasPorSucursalTests
{
    static Task<ReportResult> Run(ScriptedQueryRunner db, FilterParams? filters = null) =>
        new ExistenciasPorSucursal().RunAsync(
            db, Stock.Config, filters ?? Stock.Filters, CancellationToken.None);

    [Fact]
    public async Task HasOneColumnPerConfiguredBranch()
    {
        var result = await Run(new ScriptedQueryRunner([[]]));

        Assert.Equal(
            ["Código", "Producto", "NORTE", "SUR", "Total", "Costo unitario", "Valor total"],
            result.Columns.Select(c => c.Label));
    }

    [Fact]
    public async Task ReadsTheBranchesStockAtTheCutoff()
    {
        var db = new ScriptedQueryRunner([[]]);

        await Run(
            db, Stock.Filters with { AsOfDate = new DateOnly(2025, 6, 30), Product = "AGUA" });

        var (sql, parameters) = db.Queries.Single();
        Assert.Contains("ec.CIDALMACEN IN (@almacenes)", sql);
        Assert.Equal([1, 3], (IEnumerable<int>)parameters["almacenes"]!);
        Assert.Equal(2025, parameters["anio_corte"]);
        Assert.Equal(6, parameters["mes_corte"]);
        Assert.Equal("AGUA", parameters["producto"]);
    }

    [Fact]
    public async Task CutsOffTodayWhenNoDateIsGiven()
    {
        var db = new ScriptedQueryRunner([[]]);

        await Run(db);

        Assert.Equal(2026, db.Queries[0].Parameters["anio_corte"]);
        Assert.Equal(3, db.Queries[0].Parameters["mes_corte"]);
    }

    [Fact]
    public async Task BuildsOneRowPerProductWithBranchStockTotalAndValue()
    {
        var db = new ScriptedQueryRunner(
        [
            Stock.Row("PR063", "SUERO", 1, 10, inUnits: 100, inCost: 1000),
            Stock.Row("PR063", "SUERO", 3, 5, inUnits: 50, inCost: 650),
        ]);

        var result = await Run(db);

        // Unit cost weighs both branches' purchases: (1000 + 650) / (100 + 50) = 11.
        Assert.Equal(["PR063", "SUERO", 10m, 5m, 15m, 11m, 165m], result.Rows.Single());
    }

    [Fact]
    public async Task HidesProductsWithoutStockUnlessAsked()
    {
        IReadOnlyDictionary<string, object?>[] rows =
            [Stock.Row("A", "AGUA", 1, 0), Stock.Row("B", "BOLSA", 1, 2)];

        var hidden = await Run(new ScriptedQueryRunner(rows));
        var shown = await Run(
            new ScriptedQueryRunner(rows), Stock.Filters with { IncludeZero = true });

        Assert.Equal(["B"], hidden.Rows.Select(r => r[0]));
        Assert.Equal(["A", "B"], shown.Rows.Select(r => r[0]));
    }

    [Fact]
    public async Task SortsByNameThenCodeAndTotalsUnitsAndValue()
    {
        var db = new ScriptedQueryRunner(
        [
            Stock.Row("Z1", "BOLSA", 1, 2, 1, 10),
            Stock.Row("A9", "AGUA", 3, 4, 1, 5),
        ]);

        var result = await Run(db);

        Assert.Equal(["A9", "Z1"], result.Rows.Select(r => r[0]));
        Assert.Equal(["Total", "", 2m, 4m, 6m, null, 40m], result.TotalsRow);
    }

    [Fact]
    public async Task AProductWithoutPurchasesHasNoUnitCost()
    {
        var result = await Run(new ScriptedQueryRunner([Stock.Row("A", "AGUA", 1, 3)]));

        Assert.Equal(0m, result.Rows[0][5]);
        Assert.Equal(0m, result.Rows[0][6]);
    }
}

public class UnidadesPorProductoPorMesTests
{
    static Dictionary<string, object?> Sale(string code, int month, decimal units) => new()
    {
        ["CNOMBREPRODUCTO"] = "SUERO", ["CCODIGOPRODUCTO"] = code,
        ["MONTH_START"] = new DateTime(2026, month, 1), ["UNIDADES"] = units,
    };

    static Task<ReportResult> Run(ScriptedQueryRunner db, FilterParams? filters = null) =>
        new UnidadesPorProductoPorMes().RunAsync(
            db, Stock.Config, filters ?? Stock.Filters, CancellationToken.None);

    [Fact]
    public async Task AddsTodaysStockOfAllBranchesAfterTheMonths()
    {
        var db = new ScriptedQueryRunner(
            [Sale("PR063", 1, 4), Sale("PR063", 2, 6)],
            [Stock.Row("PR063", "SUERO", 1, 10), Stock.Row("PR063", "SUERO", 3, 5)]);

        var result = await Run(db);

        Assert.Equal(
            ["Producto", "Código", "Ene 2026", "Feb 2026", "Total", "Existencia actual"],
            result.Columns.Select(c => c.Label));
        Assert.Equal(["SUERO", "PR063", 4m, 6m, 10m, 15m], result.Rows[0]);
        Assert.Equal(15m, result.TotalsRow![^1]);
    }

    [Fact]
    public async Task UsesOnlyTheChosenBranchesStock()
    {
        var db = new ScriptedQueryRunner(
            [Sale("PR063", 1, 4)],
            [Stock.Row("PR063", "SUERO", 1, 10), Stock.Row("PR063", "SUERO", 3, 5)]);

        var result = await Run(db, Stock.Filters with { BranchId = 3 });

        Assert.Equal(5m, result.Rows[0][^1]);
        Assert.Equal(3, db.Queries[0].Parameters["sucursal"]);
    }

    [Fact]
    public async Task ReadsStockAsOfTodayForTheSameProductFilter()
    {
        var db = new ScriptedQueryRunner([Sale("PR063", 1, 4)], []);

        await Run(db, Stock.Filters with
        {
            Product = "SUE",
            StartDate = new DateOnly(2025, 1, 1),
            EndDate = new DateOnly(2025, 1, 31),
        });

        var stock = db.Queries[1].Parameters;
        Assert.Equal("SUE", stock["producto"]);
        Assert.Equal(2026, stock["anio_corte"]);
        Assert.Equal(3, stock["mes_corte"]);
    }

    [Fact]
    public async Task ProductsWithoutStockShowZero()
    {
        var result = await Run(new ScriptedQueryRunner([Sale("X1", 1, 4)], []));

        Assert.Equal(0m, result.Rows[0][^1]);
    }
}
