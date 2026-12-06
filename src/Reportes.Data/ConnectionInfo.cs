using System.Text;
using Microsoft.Data.SqlClient;

namespace Reportes.Data;

public enum AuthMode { SqlServer, Windows }

/// <summary>What the user types on the connection screen.</summary>
public sealed record ConnectionInfo(string Server, AuthMode Auth, string User, string Password)
{
    public string ConnectionString(string? database = null)
    {
        var csb = new SqlConnectionStringBuilder
        {
            DataSource = Server.Trim(),
            InitialCatalog = database ?? "master",
            // CONTPAQi installs SQL Server with a self-signed certificate.
            Encrypt = SqlConnectionEncryptOption.Mandatory,
            TrustServerCertificate = true,
            ApplicationIntent = ApplicationIntent.ReadOnly,
            ApplicationName = "Reportes para CONTPAQi",
            ConnectTimeout = 10,
        };
        if (Auth == AuthMode.Windows)
            csb.IntegratedSecurity = true;
        else
            (csb.UserID, csb.Password) = (User, Password);
        return csb.ConnectionString;
    }

    bool PrintMembers(StringBuilder builder)
    {
        builder.Append($"Server = {Server}, Auth = {Auth}, User = {User}");
        return true;
    }
}
