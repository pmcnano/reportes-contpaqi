using Reportes.App.ViewModels;
using Reportes.Data;

namespace Reportes.App.Tests;

public sealed class ConnectionViewModelTests : IDisposable
{
    readonly FakeServer server = new() { Companies = [Sample.Prueba, Sample.GP] };
    readonly TempSettings settings = new();

    public void Dispose() => settings.Dispose();

    ConnectionViewModel Screen(SavedSession? saved = null, string? error = null) =>
        new(server, settings.Store, saved, error);

    static ConnectionViewModel Filled(ConnectionViewModel screen)
    {
        (screen.Server, screen.User, screen.Password) = ("SERVIDOR\\COMPAC", "lector", "s3cr3t");
        return screen;
    }

    [Fact]
    public void PrefillsTheSavedConnectionAndShowsTheStartupError()
    {
        var screen = Screen(Sample.Session, "Usuario o contraseña incorrectos.");

        Assert.Equal("SERVIDOR\\COMPAC", screen.Server);
        Assert.Equal("lector", screen.User);
        Assert.Equal("s3cr3t", screen.Password);
        Assert.Equal("Usuario o contraseña incorrectos.", screen.Error);
    }

    [Fact]
    public async Task TestingTheConnectionListsTheCompanies()
    {
        var screen = Filled(Screen());

        await screen.TestConnectionCommand.ExecuteAsync(null);

        Assert.Equal([Sample.Prueba, Sample.GP], screen.Companies);
        Assert.Null(screen.Error);
        Assert.Equal(
            new ConnectionInfo("SERVIDOR\\COMPAC", AuthMode.SqlServer, "lector", "s3cr3t"),
            server.LastConnection);
    }

    [Fact]
    public async Task PreselectsTheSavedCompany()
    {
        var screen = Screen(Sample.Session);

        await screen.TestConnectionCommand.ExecuteAsync(null);

        Assert.Equal(Sample.GP, screen.SelectedCompany);
    }

    [Fact]
    public async Task PreselectsTheOnlyCompany()
    {
        server.Companies = [Sample.Prueba];
        var screen = Filled(Screen());

        await screen.TestConnectionCommand.ExecuteAsync(null);

        Assert.Equal(Sample.Prueba, screen.SelectedCompany);
    }

    [Fact]
    public async Task AFailedConnectionShowsItsMessageAndNoCompanies()
    {
        server.FailWith = "Usuario o contraseña incorrectos.";
        var screen = Filled(Screen());

        await screen.TestConnectionCommand.ExecuteAsync(null);

        Assert.Equal("Usuario o contraseña incorrectos.", screen.Error);
        Assert.Empty(screen.Companies);
        Assert.False(screen.IsBusy);
    }

    [Fact]
    public async Task ExplainsWhenTheLoginCanOpenNoCompany()
    {
        server.Companies = [];
        var screen = Filled(Screen());

        await screen.TestConnectionCommand.ExecuteAsync(null);

        Assert.StartsWith("El usuario no tiene acceso a ninguna empresa", screen.Error);
    }

    [Theory]
    [InlineData(" ", "lector", "Escribe el nombre del servidor.")]
    [InlineData("SERVIDOR", " ", "Escribe el usuario de SQL Server.")]
    public async Task AsksForMissingFieldsWithoutCallingTheServer(
        string serverName, string user, string expected)
    {
        var screen = Filled(Screen());
        (screen.Server, screen.User) = (serverName, user);

        await screen.TestConnectionCommand.ExecuteAsync(null);

        Assert.Equal(expected, screen.Error);
        Assert.Equal(0, server.Calls);
    }

    [Fact]
    public async Task WindowsAuthenticationNeedsNoUser()
    {
        var screen = Filled(Screen());
        (screen.User, screen.UseWindowsAuth) = ("", true);

        await screen.TestConnectionCommand.ExecuteAsync(null);

        Assert.Equal(AuthMode.Windows, server.LastConnection?.Auth);
    }

    [Fact]
    public async Task EditingTheConnectionClearsTheCompaniesFromTheOldOne()
    {
        var screen = Filled(Screen());
        await screen.TestConnectionCommand.ExecuteAsync(null);

        screen.Password = "otra";

        Assert.Empty(screen.Companies);
        Assert.Null(screen.SelectedCompany);
    }

    [Fact]
    public async Task ContinuingNeedsACompany()
    {
        var screen = Filled(Screen());
        Assert.False(screen.ContinueCommand.CanExecute(null));

        await screen.TestConnectionCommand.ExecuteAsync(null);
        screen.SelectedCompany = Sample.GP;

        Assert.True(screen.ContinueCommand.CanExecute(null));
    }

    [Fact]
    public async Task ContinuingSavesTheSessionAndAnnouncesIt()
    {
        var screen = Filled(Screen());
        SavedSession? announced = null;
        screen.Connected += session => announced = session;
        await screen.TestConnectionCommand.ExecuteAsync(null);
        screen.SelectedCompany = Sample.GP;

        screen.ContinueCommand.Execute(null);

        Assert.Equal(Sample.Session, announced);
        Assert.Equal(Sample.Session, settings.Store.Load());
    }
}
