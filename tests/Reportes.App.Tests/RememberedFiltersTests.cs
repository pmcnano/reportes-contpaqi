using Reportes.App.ViewModels;
using Reportes.Core;
using Reportes.Core.Reports;
using Reportes.Data;

namespace Reportes.App.Tests;

public class RememberedFiltersTests
{
    static readonly DateOnly Today = new(2026, 12, 5);
    readonly FakeQueryRunner db = new();
    SavedFilters? remembered;

    ReportViewModel Open(Report report, SavedFilters? saved) =>
        new(report, db, Sample.Config, new FakeFileSaver(), Today, saved, f => remembered = f);

    [Fact]
    public void AQuickRangeFollowsToday()
    {
        var report = Open(new ReporteDeVentas(), new SavedFilters { Preset = "Mes anterior" });

        Assert.Equal(new DateTime(2026, 11, 1), report.StartDate);
        Assert.Equal(new DateTime(2026, 11, 30), report.EndDate);
    }

    [Fact]
    public void RestoresCustomDatesTextAndBranch()
    {
        var report = Open(new ReporteDeVentas(), new SavedFilters
        {
            StartDate = new DateOnly(2025, 2, 3), EndDate = new DateOnly(2025, 3, 4),
            Customer = "ABARROTES", BranchId = 3,
        });

        Assert.Equal(new DateTime(2025, 2, 3), report.StartDate);
        Assert.Equal(new DateTime(2025, 3, 4), report.EndDate);
        Assert.Equal("ABARROTES", report.Customer);
        Assert.Equal(3, report.SelectedBranch?.Id);
    }

    [Fact]
    public void ABranchNoLongerConfiguredFallsBackToAll()
    {
        var report = Open(new ReporteDeVentas(), new SavedFilters { BranchId = 99 });

        Assert.Null(report.SelectedBranch?.Id);
    }

    [Fact]
    public void RestoresTheCustomerYearAndStockOptions()
    {
        var customer = Open(new UnidadesPorClientePorMes(), new SavedFilters
        {
            PartyCode = "C026", PartyName = "COMERCIAL SA", Year = 2024,
        });
        var stock = Open(new ExistenciasPorSucursal(), new SavedFilters
        {
            ProductCode = "PR", AsOfDate = new DateOnly(2025, 6, 30), IncludeZero = true,
        });

        Assert.Equal(new Party("C026", "COMERCIAL SA"), customer.SelectedParty);
        Assert.Equal(2024, customer.Year);
        Assert.Equal("PR", stock.ProductCode);
        Assert.Equal(new DateTime(2025, 6, 30), stock.AsOfDate);
        Assert.True(stock.IncludeZero);
    }

    [Fact]
    public async Task RemembersTheFiltersAfterEachRun()
    {
        var report = Open(new ReporteDeVentas(), null);
        report.ApplyPresetCommand.Execute(report.PresetOptions.Single(p => p.Label == "Este mes"));
        (report.Customer, report.SelectedBranch) = ("ABARROTES", report.BranchOptions[1]);

        await report.RunCommand.ExecuteAsync(null);

        Assert.Equal("Este mes", remembered?.Preset);
        Assert.Equal("ABARROTES", remembered?.Customer);
        Assert.Equal(1, remembered?.BranchId);
    }

    [Fact]
    public async Task RemembersCustomDatesWhenNoQuickRangeMatches()
    {
        var report = Open(new ReporteDeVentas(), null);
        report.StartDate = new DateTime(2026, 2, 3);

        await report.RunCommand.ExecuteAsync(null);

        Assert.Null(remembered?.Preset);
        Assert.Equal(new DateOnly(2026, 2, 3), remembered?.StartDate);
        Assert.Equal(new DateOnly(2026, 12, 5), remembered?.EndDate);
    }

    [Fact]
    public async Task TodaysStockDateIsRememberedAsToday()
    {
        var report = Open(new ExistenciasPorSucursal(), null);

        await report.RunCommand.ExecuteAsync(null);

        Assert.Null(remembered?.AsOfDate);
    }

    [Fact]
    public async Task OpeningAReportUsesItsSavedFilters()
    {
        var data = new FakeCompanyData();
        data.Filters["top_clientes"] = new SavedFilters { BranchId = 3 };
        var screen = new ReportsViewModel(
            Sample.Session, data, new FakeFileSaver(), () => Today);
        await screen.LoadAsync();

        screen.SelectedReport = screen.Reports.Single(r => r.Id == "top_clientes");
        await screen.CurrentReport!.RunCommand.ExecuteAsync(null);

        Assert.Equal(3, screen.CurrentReport.SelectedBranch?.Id);
        Assert.Equal(3, data.Filters["top_clientes"].BranchId);
    }
}
