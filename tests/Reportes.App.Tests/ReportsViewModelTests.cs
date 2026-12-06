using Reportes.App.ViewModels;
using Reportes.Core;
using Reportes.Data;

namespace Reportes.App.Tests;

public class ReportsViewModelTests
{
    static readonly DateOnly Today = new(2026, 12, 5);
    readonly FakeCompanyData data = new();

    ReportsViewModel Screen() => new(Sample.Session, data, new FakeFileSaver(), () => Today);

    static ReportEntry Entry(ReportsViewModel screen, string title) =>
        screen.Sections.SelectMany(s => s.Entries).Single(e => e.Title == title);

    [Fact]
    public async Task OpensTheDashboardOnceTheConfigurationIsRead()
    {
        var screen = Screen();

        await screen.LoadAsync();

        Assert.IsType<DashboardViewModel>(screen.Page);
        Assert.True(screen.IsDashboardSelected);
        Assert.Null(screen.Error);
    }

    // Like the web reports: opening one shows this year's data without pressing anything.
    [Fact]
    public async Task RunsAReportTheFirstTimeItOpens()
    {
        var screen = Screen();
        await screen.LoadAsync();
        var before = data.Runner.Calls;

        Entry(screen, "Reporte de Ventas").OpenCommand.Execute(null);

        Assert.Equal(before + 1, data.Runner.Calls);
        Assert.Same(screen.CurrentReport, screen.Page);
    }

    [Fact]
    public void GroupsReportsIntoStandardAndAnalysis()
    {
        var screen = Screen();

        Assert.Equal(["Reportes", "Análisis"], screen.Sections.Select(s => s.Title));
        Assert.Equal("Reporte de Ventas", screen.Sections[0].Entries[0].Title);
        Assert.Contains(screen.Sections[1].Entries, e => e.Title == "Top Clientes");
    }

    [Fact]
    public async Task MarksTheOpenReportInTheList()
    {
        var screen = Screen();
        await screen.LoadAsync();

        Entry(screen, "Top Clientes").OpenCommand.Execute(null);

        Assert.Equal("Top Clientes", screen.CurrentReport?.Title);
        Assert.False(screen.IsDashboardSelected);
        Assert.Equal(
            ["Top Clientes"],
            screen.Sections.SelectMany(s => s.Entries)
                .Where(e => e.IsSelected).Select(e => e.Title));
    }

    [Fact]
    public async Task KeepsEachReportsStateWhenComingBackToIt()
    {
        var screen = Screen();
        await screen.LoadAsync();
        Entry(screen, "Top Clientes").OpenCommand.Execute(null);
        var first = screen.CurrentReport;

        screen.ShowDashboardCommand.Execute(null);
        Entry(screen, "Top Clientes").OpenCommand.Execute(null);

        Assert.Same(first, screen.Page);
    }

    [Fact]
    public async Task GoesBackToTheSameDashboard()
    {
        var screen = Screen();
        await screen.LoadAsync();
        var dashboard = screen.Page;
        Entry(screen, "Top Clientes").OpenCommand.Execute(null);

        screen.ShowDashboardCommand.Execute(null);

        Assert.Same(dashboard, screen.Page);
        Assert.DoesNotContain(screen.Sections.SelectMany(s => s.Entries), e => e.IsSelected);
    }

    [Fact]
    public async Task OpensTheConfigurationScreen()
    {
        var screen = Screen();
        await screen.LoadAsync();

        screen.OpenConfigCommand.Execute(null);

        Assert.NotNull(screen.ConfigPage);
        Assert.Same(screen.ConfigPage, screen.Page);
    }

    [Fact]
    public async Task SavingTheConfigurationReopensTheReportWithIt()
    {
        data.Catalog = new(
            [
                new ConceptStats(10, "FACTURA NORTE", 4, 0, 5, 5),
                new ConceptStats(20, "DEV", 5, 1, 1, 1),
            ],
            [new WarehouseStats(1, "NORTE", 9), new WarehouseStats(3, "SUR", 9)]);
        var screen = Screen();
        await screen.LoadAsync();
        Entry(screen, "Reporte de Ventas").OpenCommand.Execute(null);
        var before = screen.CurrentReport;
        screen.OpenConfigCommand.Execute(null);
        var page = screen.ConfigPage!;
        await page.LoadAsync();
        var runsBefore = data.Runner.Calls;

        page.SaveCommand.Execute(null);

        Assert.Null(screen.ConfigPage);
        Assert.NotSame(before, screen.CurrentReport);
        Assert.Same(screen.CurrentReport, screen.Page);
        Assert.Equal(runsBefore + 1, data.Runner.Calls);
    }

    [Fact]
    public async Task SavingTheConfigurationFromTheDashboardRebuildsIt()
    {
        var screen = Screen();
        await screen.LoadAsync();
        var before = screen.Dashboard;
        screen.OpenConfigCommand.Execute(null);
        data.Catalog = new([new ConceptStats(10, "FACTURA", 4, 0, 5, 5)], []);
        await screen.ConfigPage!.LoadAsync();

        screen.ConfigPage.SaveCommand.Execute(null);

        Assert.IsType<DashboardViewModel>(screen.Page);
        Assert.NotSame(before, screen.Page);
    }

    [Fact]
    public async Task CancellingTheConfigurationGoesBackWhereItWas()
    {
        var screen = Screen();
        await screen.LoadAsync();
        Entry(screen, "Top Clientes").OpenCommand.Execute(null);
        var before = screen.CurrentReport;
        screen.OpenConfigCommand.Execute(null);

        screen.ConfigPage!.CancelCommand.Execute(null);

        Assert.Null(screen.ConfigPage);
        Assert.Same(before, screen.Page);
    }

    [Fact]
    public async Task ListsTheServersCompaniesToSwitchTo()
    {
        var server = new FakeServer { Companies = [Sample.Prueba, Sample.GP] };
        var screen = new ReportsViewModel(
            Sample.Session, data, new FakeFileSaver(), () => Today, server);

        await screen.LoadAsync();

        Assert.Equal([Sample.Prueba, Sample.GP], screen.Companies);
        Assert.Equal(Sample.GP, screen.CurrentCompany);
        Assert.Equal(Sample.Session.Connection, server.LastConnection);
    }

    [Fact]
    public async Task ChoosingAnotherCompanyAsksToSwitch()
    {
        var server = new FakeServer { Companies = [Sample.Prueba, Sample.GP] };
        var screen = new ReportsViewModel(
            Sample.Session, data, new FakeFileSaver(), () => Today, server);
        await screen.LoadAsync();
        Company? chosen = null;
        screen.CompanyChosen += company => chosen = company;

        screen.CurrentCompany = Sample.GP;
        Assert.Null(chosen);
        screen.CurrentCompany = Sample.Prueba;

        Assert.Equal(Sample.Prueba, chosen);
    }

    [Fact]
    public async Task ACompanyListThatFailsLeavesTheReportsWorking()
    {
        var server = new FakeServer { FailWith = "No se pudo conectar con el servidor." };
        var screen = new ReportsViewModel(
            Sample.Session, data, new FakeFileSaver(), () => Today, server);

        await screen.LoadAsync();

        Assert.Empty(screen.Companies);
        Assert.Null(screen.Error);
        Assert.IsType<DashboardViewModel>(screen.Page);
    }

    [Fact]
    public async Task ExplainsWhyTheConfigurationCouldNotBeRead()
    {
        data.FailWith =
            new ConnectionFailedException("No se pudo conectar con el servidor.", new());
        var screen = Screen();

        await screen.LoadAsync();

        Assert.Equal("No se pudo conectar con el servidor.", screen.Error);
        Assert.Null(screen.Page);
        Assert.False(screen.IsLoading);
    }
}
