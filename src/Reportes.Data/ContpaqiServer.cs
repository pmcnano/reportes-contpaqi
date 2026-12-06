using Microsoft.Data.SqlClient;

namespace Reportes.Data;

/// <summary>A connection attempt failed; Message is Spanish and meant for the user.</summary>
public sealed class ConnectionFailedException(string message, Exception inner)
    : Exception(message, inner);

public interface IContpaqiServer
{
    /// <summary>The companies this login can open. Throws ConnectionFailedException.</summary>
    Task<IReadOnlyList<Company>> ListCompaniesAsync(
        ConnectionInfo connection, CancellationToken ct);
}

public sealed class ContpaqiServer : IContpaqiServer
{
    const string AccessibleDatabases =
        "SELECT name FROM sys.databases WHERE HAS_DBACCESS(name) = 1";
    const string Companies =
        "SELECT CIDEMPRESA, CNOMBREEMPRESA, CRUTADATOS FROM CompacWAdmin.dbo.Empresas";

    public async Task<IReadOnlyList<Company>> ListCompaniesAsync(
        ConnectionInfo connection, CancellationToken ct)
    {
        try
        {
            await using var conn = new SqlConnection(connection.ConnectionString());
            await conn.OpenAsync(ct);

            var databases = await ReadAsync(conn, AccessibleDatabases, r => r.GetString(0), ct);
            var rows = await ReadAsync(conn, Companies, CompanyRowFrom, ct);
            return Company.ListFrom(rows, databases);
        }
        catch (SqlException e)
        {
            throw new ConnectionFailedException(ConnectionErrors.Describe(e), e);
        }
    }

    static CompanyRow CompanyRowFrom(SqlDataReader r) =>
        new(r.GetInt32(0), r.GetString(1), r.IsDBNull(2) ? "" : r.GetString(2));

    static async Task<List<T>> ReadAsync<T>(
        SqlConnection conn, string sql, Func<SqlDataReader, T> map, CancellationToken ct)
    {
        await using var cmd = new SqlCommand(sql, conn);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var results = new List<T>();
        while (await reader.ReadAsync(ct)) results.Add(map(reader));
        return results;
    }
}
