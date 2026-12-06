using Reportes.Core;

namespace Reportes.Core.Tests;

public class DashboardTests
{
    static readonly CompanyConfig Config = new([22, 23], [22], [], [], []);
    static readonly DateOnly Today = new(2026, 3, 15);

    static Dictionary<string, object?> Kpi(decimal sales, decimal units, decimal customers) =>
        new() { ["IMPORTE"] = sales, ["UNIDADES"] = units, ["CLIENTES"] = customers };

    static Dictionary<string, object?> Month(int year, int month, decimal sales) =>
        new() { ["ANIO"] = (decimal)year, ["MES"] = (decimal)month, ["IMPORTE"] = sales };

    static Dictionary<string, object?> Ranked(string name, string code, decimal value) =>
        new() { ["NOMBRE"] = name, ["CODIGO"] = code, ["VALOR"] = value };

    static ScriptedQueryRunner Db(
        IReadOnlyDictionary<string, object?>[]? months = null,
        IReadOnlyDictionary<string, object?>[]? topCustomers = null) => new(
        [Kpi(1200, 50, 10)],
        [Kpi(1000, 40, 12)],
        months ?? [],
        topCustomers ?? [],
        [],
        []);

    static Task<Dashboard> Load(ScriptedQueryRunner db, int year = 2026) =>
        DashboardData.LoadAsync(db, Config, year, Today, CancellationToken.None);

    [Fact]
    public async Task ComparesTheYearSoFarWithTheSamePeriodLastYear()
    {
        var db = Db();

        var dashboard = await Load(db);

        Assert.Equal(new DateTime(2026, 1, 1), db.Queries[0].Parameters["desde"]);
        Assert.Equal(new DateTime(2026, 3, 15), db.Queries[0].Parameters["hasta"]);
        Assert.Equal(new DateTime(2025, 1, 1), db.Queries[1].Parameters["desde"]);
        Assert.Equal(new DateTime(2025, 3, 15), db.Queries[1].Parameters["hasta"]);
        Assert.Equal("Ene–Mar", dashboard.PeriodLabel);
    }

    [Fact]
    public async Task APastYearComparesWholeYears()
    {
        var db = Db();

        var dashboard = await Load(db, year: 2024);

        Assert.Equal(new DateTime(2024, 12, 31), db.Queries[0].Parameters["hasta"]);
        Assert.Equal(new DateTime(2023, 1, 1), db.Queries[1].Parameters["desde"]);
        Assert.Equal(new DateTime(2023, 12, 31), db.Queries[1].Parameters["hasta"]);
        Assert.Equal("Ene–Dic", dashboard.PeriodLabel);
    }

    [Fact]
    public async Task ReportsSalesUnitsAndCustomersWithTheirChange()
    {
        var dashboard = await Load(Db());

        Assert.Equal(new Kpi(1200m, 1000m), dashboard.Sales);
        Assert.Equal(new Kpi(50m, 40m), dashboard.Units);
        Assert.Equal(new Kpi(10m, 12m), dashboard.Customers);
        Assert.Equal(20m, dashboard.Sales.ChangePercent);
        Assert.Equal(-16.7m, dashboard.Customers.ChangePercent);
    }

    [Fact]
    public void AChangeFromNothingHasNoPercent() => Assert.Null(new Kpi(5, 0).ChangePercent);

    [Fact]
    public async Task CountsEachInvoiceOnceAndSkipsCancelledOnes()
    {
        var db = Db();

        await Load(db);

        Assert.All(db.Queries, q => Assert.Contains("d.CCANCELADO = 0", q.Sql));
        Assert.Contains("SELECT SUM(CNETO) FROM docs", db.Queries[0].Sql);
        Assert.Equal([22, 23], (IEnumerable<int>)db.Queries[0].Parameters["conceptos"]!);
    }

    [Fact]
    public async Task SpreadsMonthlySalesOverTwelveMonthsAndStopsAtTheCurrentOne()
    {
        var dashboard = await Load(Db(months:
        [
            Month(2026, 1, 100), Month(2026, 3, 30), Month(2025, 2, 80), Month(2025, 12, 90),
        ]));

        var monthly = dashboard.Monthly;
        Assert.Equal([100m, 0m, 30m, null, null, null, null, null, null, null, null, null],
            monthly.Current);
        Assert.Equal([0m, 80m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 90m], monthly.Previous);
        Assert.Equal(3, monthly.MonthInProgress);
    }

    [Fact]
    public async Task APastYearHasNoMonthInProgress()
    {
        var dashboard = await Load(Db(), year: 2024);

        Assert.Null(dashboard.Monthly.MonthInProgress);
        Assert.Equal(12, dashboard.Monthly.Current.Count(v => v is not null));
    }

    [Fact]
    public async Task AddsTheCodeOnlyToNamesThatRepeatInATopList()
    {
        var dashboard = await Load(Db(topCustomers:
        [
            Ranked("ACME", "C1", 900), Ranked("BETA", "C2", 500), Ranked("ACME", "C3", 100),
        ]));

        Assert.Equal(
            ["ACME (C1)", "BETA", "ACME (C3)"], dashboard.TopCustomers.Select(r => r.Label));
        Assert.Equal(900m, dashboard.TopCustomers[0].Value);
    }
}
