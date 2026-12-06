using System.Text;
using Reportes.App.ViewModels;
using Reportes.Core.Reports;

namespace Reportes.App.Tests;

public class ResultGridTests
{
    static readonly DateOnly Today = new(2026, 12, 5);
    readonly FakeQueryRunner db = new();
    readonly FakeFileSaver saver = new();

    static Dictionary<string, object?> Sale(string customer, decimal amount) =>
        new(Sample.SaleRow(amount)) { ["CRAZONSOCIAL"] = customer };

    async Task<ReportViewModel> Ran()
    {
        db.Rows = [Sale("ÁLAMO", 9m), Sale("Zeta", 10m), Sale("beta", 2m)];
        var report = new ReportViewModel(new ReporteDeVentas(), db, Sample.Config, saver, Today);
        await report.RunCommand.ExecuteAsync(null);
        return report;
    }

    static string[] Customers(ReportViewModel report) =>
        [.. report.GridRows.Where(r => !r.IsTotal).Select(r => r.Cells[3])];

    const int Amount = 14, Customer = 3;

    [Fact]
    public async Task SortsByTheRealValuesNotTheText()
    {
        var report = await Ran();

        report.SortCommand.Execute(Amount);

        Assert.Equal(["beta", "ÁLAMO", "Zeta"], Customers(report));
        Assert.True(report.GridRows[^1].IsTotal);
        Assert.Equal((Amount, false), (report.SortColumn, report.SortDescending));
    }

    [Fact]
    public async Task SortingTheSameColumnAgainReversesIt()
    {
        var report = await Ran();

        report.SortCommand.Execute(Amount);
        report.SortCommand.Execute(Amount);

        Assert.Equal(["Zeta", "ÁLAMO", "beta"], Customers(report));
        Assert.True(report.SortDescending);
    }

    [Fact]
    public async Task SortsTextTheSpanishWay()
    {
        var report = await Ran();

        report.SortCommand.Execute(Customer);

        Assert.Equal(["ÁLAMO", "beta", "Zeta"], Customers(report));
    }

    [Fact]
    public async Task SearchKeepsMatchingRowsIgnoringCaseAndAccents()
    {
        var report = await Ran();

        report.Search = "alamo";

        Assert.Equal(["ÁLAMO"], Customers(report));
        Assert.DoesNotContain(report.GridRows, r => r.IsTotal);
        Assert.Equal("1 de 3 filas", report.Summary);
    }

    [Fact]
    public async Task ClearingTheSearchBringsEverythingBack()
    {
        var report = await Ran();
        report.Search = "zeta";

        report.Search = "";

        Assert.Equal(4, report.GridRows.Count);
        Assert.Equal("3 filas", report.Summary);
    }

    [Fact]
    public async Task ANewRunKeepsTheSortButStartsWithoutSearch()
    {
        var report = await Ran();
        report.SortCommand.Execute(Amount);
        report.Search = "zeta";

        await report.RunCommand.ExecuteAsync(null);

        Assert.Equal("", report.Search);
        Assert.Equal(["beta", "ÁLAMO", "Zeta"], Customers(report));
    }

    [Fact]
    public async Task ExportsWhatIsShown()
    {
        var report = await Ran();
        report.SortCommand.Execute(Amount);
        report.Search = "ETA";

        await report.ExportCsvCommand.ExecuteAsync(null);

        var lines = Encoding.UTF8.GetString(saver.SavedContent!).TrimEnd().Split("\r\n");
        Assert.Equal(3, lines.Length);
        Assert.Contains("beta", lines[1]);
        Assert.Contains("Zeta", lines[2]);
    }
}
