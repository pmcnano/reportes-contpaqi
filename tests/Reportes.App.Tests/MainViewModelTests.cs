using Reportes.App.ViewModels;
using Reportes.Data;

namespace Reportes.App.Tests;

public sealed class MainViewModelTests : IDisposable
{
    readonly FakeServer server = new() { Companies = [Sample.GP] };
    readonly TempSettings settings = new();

    public void Dispose() => settings.Dispose();

    async Task<MainViewModel> Started()
    {
        var main = new MainViewModel(
            server, settings.Store, _ => new FakeCompanyData(), new FakeFileSaver(),
            () => new DateOnly(2026, 12, 5));
        await main.StartAsync();
        return main;
    }

    [Fact]
    public async Task OpensTheConnectionScreenOnFirstRun()
    {
        var main = await Started();

        Assert.IsType<ConnectionViewModel>(main.CurrentPage);
    }

    [Fact]
    public async Task GoesStraightToTheReportsWhenTheSavedSessionStillWorks()
    {
        settings.Store.Save(Sample.Session);

        var main = await Started();

        var reports = Assert.IsType<ReportsViewModel>(main.CurrentPage);
        Assert.Equal(Sample.GP, reports.Session.Company);
    }

    [Fact]
    public async Task ShowsWhySavedSessionFailedOnThePrefilledConnectionScreen()
    {
        settings.Store.Save(Sample.Session);
        server.FailWith = "No se pudo conectar con el servidor.";

        var main = await Started();

        var screen = Assert.IsType<ConnectionViewModel>(main.CurrentPage);
        Assert.Equal("No se pudo conectar con el servidor.", screen.Error);
        Assert.Equal("SERVIDOR\\COMPAC", screen.Server);
    }

    [Fact]
    public async Task ExplainsWhenTheSavedCompanyIsNoLongerAvailable()
    {
        settings.Store.Save(Sample.Session);
        server.Companies = [Sample.Prueba];

        var main = await Started();

        var screen = Assert.IsType<ConnectionViewModel>(main.CurrentPage);
        Assert.Contains("adDISTRIBUIDORA_VALLE", screen.Error);
    }

    [Fact]
    public async Task AsksForThePasswordWhenItWasNotSaved()
    {
        settings.Store.Save(Sample.Session with
        {
            Connection = Sample.Session.Connection with { Password = "" },
        });

        var main = await Started();

        Assert.IsType<ConnectionViewModel>(main.CurrentPage);
        Assert.Equal(0, server.Calls);
    }

    [Fact]
    public async Task ConnectingFromTheConnectionScreenOpensTheReports()
    {
        var main = await Started();
        var screen = (ConnectionViewModel)main.CurrentPage!;
        (screen.Server, screen.User, screen.Password) = ("SERVIDOR\\COMPAC", "lector", "s3cr3t");
        await screen.TestConnectionCommand.ExecuteAsync(null);

        screen.ContinueCommand.Execute(null);

        Assert.IsType<ReportsViewModel>(main.CurrentPage);
    }

    [Fact]
    public async Task SwitchingCompanyOpensItsReportsAndRemembersIt()
    {
        server.Companies = [Sample.GP, Sample.Prueba];
        settings.Store.Save(Sample.Session);
        var main = await Started();
        var reports = (ReportsViewModel)main.CurrentPage!;
        await reports.LoadAsync();

        reports.CurrentCompany = Sample.Prueba;

        var switched = Assert.IsType<ReportsViewModel>(main.CurrentPage);
        Assert.NotSame(reports, switched);
        Assert.Equal(Sample.Prueba, switched.Session.Company);
        Assert.Equal(Sample.Prueba, settings.Store.Load()?.Company);
    }

    [Fact]
    public async Task ChangingTheConnectionFromTheReportsReturnsToThePrefilledScreen()
    {
        settings.Store.Save(Sample.Session);
        var main = await Started();

        ((ReportsViewModel)main.CurrentPage!).ChangeConnectionCommand.Execute(null);

        var screen = Assert.IsType<ConnectionViewModel>(main.CurrentPage);
        Assert.Equal("lector", screen.User);
        Assert.Null(screen.Error);
    }
}
