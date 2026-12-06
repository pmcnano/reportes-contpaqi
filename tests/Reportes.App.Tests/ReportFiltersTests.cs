using Reportes.App.ViewModels;
using Reportes.Core;
using Reportes.Core.Reports;

namespace Reportes.App.Tests;

public class ReportFiltersTests
{
    static readonly DateOnly Today = new(2026, 12, 5);
    readonly FakeQueryRunner db = new();
    readonly FakeFileSaver saver = new();

    ReportViewModel Open(Report report) => new(report, db, Sample.Config, saver, Today);

    static Dictionary<string, object?> PartyRow(string code, string name) =>
        new() { ["CCODIGOCLIENTE"] = code, ["CRAZONSOCIAL"] = name };

    [Fact]
    public async Task PassesTheProductName()
    {
        var report = Open(new VentasPorProductoPorMes());
        report.Product = " BOLSA ";

        await report.RunCommand.ExecuteAsync(null);

        Assert.True(report.ShowProduct);
        Assert.Equal("BOLSA", db.LastParameters!["producto"]);
    }

    [Fact]
    public async Task TheYearStartsOnTheCurrentOneAndNamesTheExport()
    {
        var report = Open(new UnidadesPorClientePorMes());
        report.SelectedParty = new Party("C026", "COMERCIAL SA");
        Assert.True(report.ShowYear);
        Assert.Equal(2026, report.Year);

        report.Year = 2025;
        await report.RunCommand.ExecuteAsync(null);
        await report.ExportCsvCommand.ExecuteAsync(null);

        Assert.Equal(2025, db.LastParameters!["anio"]);
        Assert.Equal("unidades_por_cliente_por_mes-2025.csv", saver.SavedName);
    }

    [Fact]
    public async Task ReportsWithoutAYearFilterAreNamedByDateRange()
    {
        var report = Open(new ReporteDeCompras());
        await report.RunCommand.ExecuteAsync(null);

        await report.ExportCsvCommand.ExecuteAsync(null);

        Assert.Equal("reporte_de_compras-20260101-20261205.csv", saver.SavedName);
    }

    [Fact]
    public async Task SearchesCustomersAndFiltersByTheChosenCode()
    {
        var report = Open(new UnidadesPorClientePorAnio());
        db.Rows = [PartyRow("C026", "COMERCIAL SA")];

        var found = await report.SearchPartiesAsync("comercial", default);
        report.SelectedParty = (Party)found.Single();
        db.Rows = [];
        await report.RunCommand.ExecuteAsync(null);

        Assert.True(report.ShowPartySearch);
        Assert.Equal("Cliente", report.PartyLabel);
        Assert.Equal("C026", db.LastParameters!["cliente_codigo"]);
    }

    [Fact]
    public async Task SearchesOnlySuppliersForPurchases()
    {
        var report = Open(new ReporteDeCompras());
        db.Rows = [PartyRow("P07", "PROVEEDORA OMEGA")];

        report.SelectedParty = (Party)(await report.SearchPartiesAsync("ome", default)).Single();
        Assert.Contains("CTIPOCLIENTE IN (2, 3)", db.LastSql);
        db.Rows = [];
        await report.RunCommand.ExecuteAsync(null);

        Assert.Equal("Proveedor", report.PartyLabel);
        Assert.Equal("P07", db.LastParameters!["proveedor_codigo"]);
        Assert.Null(db.LastParameters["cliente_codigo"]);
    }

    [Fact]
    public async Task PassesTheStockFilters()
    {
        var report = Open(new ExistenciasPorSucursal());
        Assert.True(report.ShowProductCode && report.ShowAsOfDate && report.ShowIncludeZero);
        Assert.False(report.ShowDateRange);
        Assert.Equal(new DateTime(2026, 12, 5), report.AsOfDate);

        (report.ProductCode, report.AsOfDate, report.IncludeZero) =
            (" PR ", new DateTime(2025, 6, 30), true);
        await report.RunCommand.ExecuteAsync(null);

        Assert.Equal("PR", db.LastParameters!["codigo"]);
        Assert.Equal(2025, db.LastParameters["anio_corte"]);
        Assert.Equal(6, db.LastParameters["mes_corte"]);
    }

    [Fact]
    public async Task CurrentStockIsAsOfTheAppsToday()
    {
        var report = Open(new UnidadesPorProductoPorMes());
        report.ApplyPresetCommand.Execute(
            report.PresetOptions.Single(p => p.Label == "Año anterior"));

        await report.RunCommand.ExecuteAsync(null);

        Assert.Equal(2026, db.LastParameters!["anio_corte"]);
        Assert.Equal(12, db.LastParameters["mes_corte"]);
    }

    [Fact]
    public async Task AsksForACustomerBeforeRunningAPerCustomerReport()
    {
        var report = Open(new UnidadesPorClientePorMes());

        await report.RunCommand.ExecuteAsync(null);

        Assert.Equal("Busca y elige un cliente para ver este reporte.", report.Hint);
        Assert.Null(report.Summary);
        Assert.Equal(0, db.Calls);
    }

    [Fact]
    public async Task TheHintGoesAwayOnceACustomerIsChosen()
    {
        var report = Open(new UnidadesPorClientePorMes());
        await report.RunCommand.ExecuteAsync(null);

        report.SelectedParty = new Party("C026", "COMERCIAL SA");
        await report.RunCommand.ExecuteAsync(null);

        Assert.Null(report.Hint);
    }
}
