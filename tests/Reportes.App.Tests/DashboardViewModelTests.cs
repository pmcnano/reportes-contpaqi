using Reportes.App.ViewModels;
using Reportes.Core;
using Reportes.Data;

namespace Reportes.App.Tests;

public class DashboardViewModelTests
{
    static readonly DateOnly Today = new(2026, 3, 15);
    readonly FakeQueryRunner db = new();

    DashboardViewModel Dashboard() => new(db, Sample.Config, Today);

    static Dictionary<string, object?> Kpi(decimal sales, decimal units, decimal customers) =>
        new() { ["IMPORTE"] = sales, ["UNIDADES"] = units, ["CLIENTES"] = customers };

    void Answer(params IReadOnlyDictionary<string, object?>[][] responses)
    {
        foreach (var rows in responses) db.Script.Enqueue(rows);
    }

    [Fact]
    public async Task ShowsTheThreeFiguresWithTheirChange()
    {
        Answer(
            [Kpi(12_480_350.25m, 1_950_000m, 60m)],
            [Kpi(11_025_000m, 2_000_000m, 60m)]);
        var dashboard = Dashboard();

        await dashboard.LoadCommand.ExecuteAsync(null);

        var (sales, units, customers) =
            (dashboard.Tiles[0], dashboard.Tiles[1], dashboard.Tiles[2]);
        Assert.Equal("Ventas Ene–Mar 2026", sales.Label);
        Assert.Equal("$12,480,350", sales.Value);
        Assert.Equal("2025, mismo periodo: $11,025,000", sales.Comparison);
        Assert.Equal("↑ 13.2%", sales.Change);
        Assert.Equal(Trend.Up, sales.Trend);
        Assert.Equal("1,950,000", units.Value);
        Assert.Equal(Trend.Down, units.Trend);
        Assert.Equal("↓ 2.5%", units.Change);
        Assert.Equal("Sin cambio", customers.Change);
        Assert.Equal(Trend.Flat, customers.Trend);
    }

    [Fact]
    public async Task HasNoChangeWhenLastYearHadNothing()
    {
        Answer([Kpi(5, 5, 1)], [Kpi(0, 0, 0)]);
        var dashboard = Dashboard();

        await dashboard.LoadCommand.ExecuteAsync(null);

        Assert.Null(dashboard.Tiles[0].Change);
        Assert.Equal(Trend.Flat, dashboard.Tiles[0].Trend);
    }

    [Fact]
    public async Task OffersTheMonthlySalesAsATableToo()
    {
        Answer([], [],
        [
            new Dictionary<string, object?> { ["ANIO"] = 2026m, ["MES"] = 1m, ["IMPORTE"] = 100m },
            new Dictionary<string, object?> { ["ANIO"] = 2025m, ["MES"] = 1m, ["IMPORTE"] = 80m },
        ]);
        var dashboard = Dashboard();

        await dashboard.LoadCommand.ExecuteAsync(null);

        Assert.Equal("Ventas mensuales 2026 vs 2025", dashboard.MonthlyTitle);
        Assert.Equal(12, dashboard.MonthlyRows.Count);
        Assert.Equal(new MonthRow("Ene", "$100", "$80"), dashboard.MonthlyRows[0]);
        Assert.Equal(new MonthRow("Abr", "", "$0"), dashboard.MonthlyRows[3]);
    }

    [Fact]
    public async Task LoadsTheChosenYear()
    {
        var dashboard = Dashboard();
        Assert.Equal(2026, dashboard.Year);

        dashboard.Year = 2024;
        await dashboard.LoadCommand.ExecuteAsync(null);

        Assert.Equal(2024, db.LastParameters!["anio"]);
        Assert.Equal("Ventas Ene–Dic 2024", dashboard.Tiles[0].Label);
    }

    [Fact]
    public async Task ExplainsWhyItCouldNotLoad()
    {
        db.FailWith = new ConnectionFailedException("No se pudo conectar con el servidor.", new());
        var dashboard = Dashboard();

        await dashboard.LoadCommand.ExecuteAsync(null);

        Assert.Equal("No se pudo conectar con el servidor.", dashboard.Error);
        Assert.False(dashboard.IsLoading);
    }
}
