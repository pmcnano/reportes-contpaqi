using Microsoft.Data.SqlClient;
using Reportes.Data;

namespace Reportes.Data.Tests;

public class ConnectionInfoTests
{
    static readonly ConnectionInfo SqlLogin =
        new("SERVIDOR\\COMPAC", AuthMode.SqlServer, "lector", "s3cr3t");

    static SqlConnectionStringBuilder Built(ConnectionInfo info, string? database = null) =>
        new(info.ConnectionString(database));

    [Fact]
    public void UsesTheServerAndSqlLogin()
    {
        var csb = Built(SqlLogin);

        Assert.Equal("SERVIDOR\\COMPAC", csb.DataSource);
        Assert.Equal("lector", csb.UserID);
        Assert.Equal("s3cr3t", csb.Password);
        Assert.False(csb.IntegratedSecurity);
    }

    // CONTPAQi's SQL Server ships a self-signed certificate, and SqlClient encrypts by default.
    [Fact]
    public void EncryptsAndTrustsTheServerCertificate()
    {
        var csb = Built(SqlLogin);

        Assert.Equal(SqlConnectionEncryptOption.Mandatory, csb.Encrypt);
        Assert.True(csb.TrustServerCertificate);
    }

    [Fact]
    public void AsksForReadOnlyAccessWithAShortTimeout()
    {
        var csb = Built(SqlLogin);

        Assert.Equal(ApplicationIntent.ReadOnly, csb.ApplicationIntent);
        Assert.Equal(10, csb.ConnectTimeout);
        Assert.Equal("Reportes para CONTPAQi", csb.ApplicationName);
    }

    [Fact]
    public void OpensTheGivenDatabaseOrMasterByDefault()
    {
        Assert.Equal("master", Built(SqlLogin).InitialCatalog);
        var company = Built(SqlLogin, "adDISTRIBUIDORA_VALLE");
        Assert.Equal("adDISTRIBUIDORA_VALLE", company.InitialCatalog);
    }

    [Fact]
    public void WindowsAuthenticationIgnoresUserAndPassword()
    {
        var csb = Built(SqlLogin with { Auth = AuthMode.Windows });

        Assert.True(csb.IntegratedSecurity);
        Assert.Equal("", csb.UserID);
        Assert.Equal("", csb.Password);
    }

    [Fact]
    public void NeverPrintsThePassword() => Assert.DoesNotContain("s3cr3t", SqlLogin.ToString());

    [Fact]
    public void TrimsTheServerName()
    {
        var csb = Built(SqlLogin with { Server = " 192.168.1.10,1433 " });
        Assert.Equal("192.168.1.10,1433", csb.DataSource);
    }
}
