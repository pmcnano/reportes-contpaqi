using System.Text;
using Reportes.App.ViewModels;
using Reportes.Core.Reports;
using Reportes.Data;

namespace Reportes.App.Tests;

public class ReportViewModelTests
{
    static readonly DateOnly Today = new(2026, 12, 5);
    readonly FakeQueryRunner db = new() { Rows = [Sample.SaleRow(3350m), Sample.SaleRow(0m)] };
    readonly FakeFileSaver saver = new();

    ReportViewModel Report() => new(new ReporteDeVentas(), db, Sample.Config, saver, Today);

    static DateTime Day(int year, int month, int day) => new(year, month, day);

    [Fact]
    public void StartsOnTheYearSoFar()
    {
        var report = Report();

        Assert.Equal(Day(2026, 1, 1), report.StartDate);
        Assert.Equal(Day(2026, 12, 5), report.EndDate);
    }

    [Fact]
    public void ShowsOnlyTheFiltersTheReportUses()
    {
        var report = Report();

        Assert.True(report.ShowDateRange);
        Assert.True(report.ShowCustomer);
        Assert.True(report.ShowBranch);
    }

    [Fact]
    public void OffersAllBranchesThenEachConfiguredOne()
    {
        var report = Report();

        Assert.Equal(["Todas", "NORTE", "SUR"], report.BranchOptions.Select(b => b.Name));
        Assert.Null(report.SelectedBranch?.Id);
    }

    [Fact]
    public void APresetSetsBothDates()
    {
        var report = Report();

        report.ApplyPresetCommand.Execute(
            report.PresetOptions.Single(p => p.Label == "Año anterior"));

        Assert.Equal(Day(2025, 1, 1), report.StartDate);
        Assert.Equal(Day(2025, 12, 31), report.EndDate);
    }

    [Fact]
    public void HighlightsThePresetMatchingTheDates()
    {
        var report = Report();
        // In December "Últimos 12 meses" is the same range as "Este año"; both light up.
        Assert.Equal(
            ["Últimos 12 meses", "Este año"],
            report.PresetOptions.Where(p => p.IsActive).Select(p => p.Label));

        report.StartDate = Day(2026, 2, 3);

        Assert.DoesNotContain(report.PresetOptions, p => p.IsActive);
    }

    [Fact]
    public void ChoosingAPresetHighlightsIt()
    {
        var report = Report();

        report.ApplyPresetCommand.Execute(
            report.PresetOptions.Single(p => p.Label == "Mes anterior"));

        Assert.Equal(
            ["Mes anterior"], report.PresetOptions.Where(p => p.IsActive).Select(p => p.Label));
    }

    [Fact]
    public async Task SaysSoWhenNothingMatchesTheFilters()
    {
        db.Rows = [];
        var report = Report();
        Assert.False(report.ShowEmpty);

        await report.RunCommand.ExecuteAsync(null);

        Assert.True(report.ShowEmpty);
    }

    [Fact]
    public async Task RunsWithTheChosenFilters()
    {
        var report = Report();
        report.StartDate = Day(2026, 3, 1);
        report.Customer = " DIVISION ";
        report.SelectedBranch = report.BranchOptions[2];

        await report.RunCommand.ExecuteAsync(null);

        Assert.Equal(Day(2026, 3, 1), db.LastParameters!["desde"]);
        Assert.Equal(Day(2026, 12, 5), db.LastParameters["hasta"]);
        Assert.Equal("DIVISION", db.LastParameters["cliente"]);
        Assert.Equal(3, db.LastParameters["sucursal"]);
    }

    [Fact]
    public async Task ShowsFormattedRowsThenTheTotalsRow()
    {
        var report = Report();

        await report.RunCommand.ExecuteAsync(null);

        Assert.Equal(3, report.GridRows.Count);
        Assert.Equal("$3,350.00", report.GridRows[0].Cells[^1]);
        Assert.Equal("–", report.GridRows[1].Cells[^1]);
        Assert.True(report.GridRows[^1].IsTotal);
        Assert.Equal("Total", report.GridRows[^1].Cells[0]);
        Assert.Equal("2 filas", report.Summary);
    }

    [Fact]
    public async Task RejectsAnInvertedDateRangeWithoutQuerying()
    {
        var report = Report();
        report.EndDate = Day(2025, 1, 1);

        await report.RunCommand.ExecuteAsync(null);

        Assert.Equal("«Hasta» es anterior a «Desde»: revisa el rango de fechas.", report.Error);
        Assert.Equal(0, db.Calls);
    }

    [Fact]
    public async Task ShowsWhyTheReportFailed()
    {
        db.FailWith = new QueryFailedException("El reporte tardó demasiado y se canceló.", new());
        var report = Report();

        await report.RunCommand.ExecuteAsync(null);

        Assert.Equal("El reporte tardó demasiado y se canceló.", report.Error);
        Assert.False(report.IsRunning);
        Assert.Empty(report.GridRows);
    }

    [Fact]
    public async Task ExportsNeedAResult()
    {
        var report = Report();
        Assert.False(report.ExportCsvCommand.CanExecute(null));

        await report.RunCommand.ExecuteAsync(null);

        Assert.True(report.ExportCsvCommand.CanExecute(null));
        Assert.True(report.ExportXlsxCommand.CanExecute(null));
    }

    [Fact]
    public async Task ExportsCsvNamedAfterTheFiltersItRanWith()
    {
        var report = Report();
        await report.RunCommand.ExecuteAsync(null);
        report.StartDate = Day(2026, 6, 1);

        await report.ExportCsvCommand.ExecuteAsync(null);

        Assert.Equal("reporte_de_ventas-20260101-20261205.csv", saver.SavedName);
        Assert.StartsWith("﻿Código Producto", Encoding.UTF8.GetString(saver.SavedContent!));
        Assert.Equal(
            "Guardado en /Users/alguien/Descargas/reporte_de_ventas-20260101-20261205.csv",
            report.Status);
    }

    [Fact]
    public async Task ExportsXlsx()
    {
        var report = Report();
        await report.RunCommand.ExecuteAsync(null);

        await report.ExportXlsxCommand.ExecuteAsync(null);

        Assert.Equal("reporte_de_ventas-20260101-20261205.xlsx", saver.SavedName);
        Assert.Equal("PK"u8.ToArray(), saver.SavedContent![..2]);
    }

    [Fact]
    public async Task CancellingTheSaveDialogSavesNothing()
    {
        saver.Cancel = true;
        var report = Report();
        await report.RunCommand.ExecuteAsync(null);

        await report.ExportCsvCommand.ExecuteAsync(null);

        Assert.Null(report.Status);
    }
}
