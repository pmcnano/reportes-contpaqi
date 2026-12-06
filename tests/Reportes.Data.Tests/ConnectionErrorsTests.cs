using Reportes.Data;

namespace Reportes.Data.Tests;

// Numbers and messages captured from real failures against SQL Server 2014 from macOS, plus
// the numbers Windows' native network layer uses for the same failures.
public class ConnectionErrorsTests
{
    const string NetworkError =
        "A network-related or instance-specific error occurred while establishing a connection " +
        "to SQL Server. (provider: TCP Provider, error: 35 - An internal exception was caught)";

    const string InstanceNotFound =
        "A network-related or instance-specific error occurred while establishing a connection " +
        "to SQL Server. (provider: TCP Provider, error: 26 - " +
        "Error Locating Server/Instance Specified)";

    [Fact]
    public void WrongUserOrPassword() =>
        Assert.Equal(
            "Usuario o contraseña incorrectos.",
            ConnectionErrors.Describe(18456, "Login failed for user 'SA'."));

    [Theory]
    [InlineData(4060)]
    [InlineData(916)]
    public void NoAccessToTheDatabase(int number) =>
        Assert.StartsWith("El usuario no tiene acceso", ConnectionErrors.Describe(number, ""));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void InstanceNotFoundSuggestsTheServerWithItsPort(int number)
    {
        var message = ConnectionErrors.Describe(number, InstanceNotFound);

        Assert.StartsWith("No se encontró la instancia", message);
        Assert.Contains("SERVIDOR,1433", message);
    }

    [Fact]
    public void UnknownHostName() =>
        Assert.StartsWith(
            "No se encontró el servidor", ConnectionErrors.Describe(11001, NetworkError));

    [Theory]
    [InlineData(258)]
    [InlineData(-2)]
    [InlineData(53)]
    [InlineData(10060)]
    [InlineData(10061)]
    public void ServerNotReachableMentionsNetworkVpnAndFirewall(int number)
    {
        var message = ConnectionErrors.Describe(number, NetworkError);

        Assert.StartsWith("No se pudo conectar con el servidor", message);
        Assert.Contains("VPN", message);
        Assert.Contains("firewall", message);
    }

    [Fact]
    public void ServerWithoutContpaqi() =>
        Assert.StartsWith(
            "Este servidor no tiene CONTPAQi",
            ConnectionErrors.Describe(208, "Invalid object name 'CompacWAdmin.dbo.Empresas'."));

    [Fact]
    public void AnythingElseKeepsTheOriginalMessage() =>
        Assert.Equal(
            "No se pudo conectar: Something odd.",
            ConnectionErrors.Describe(12345, "Something odd."));
}
