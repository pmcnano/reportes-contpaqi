using Microsoft.Data.SqlClient;
using Reportes.Core;

namespace Reportes.Data;

/// <summary>A query failed after connecting; Message is Spanish and meant for the user.</summary>
public sealed class QueryFailedException(string message, Exception inner)
    : Exception(message, inner);

/// <summary>Runs report SQL against one company database.</summary>
public sealed class SqlQueryRunner(ConnectionInfo connection, string database) : IQueryRunner
{
    const int TimeoutSeconds = 300;

    public async Task<IReadOnlyList<IReadOnlyDictionary<string, object?>>> QueryAsync(
        string sql, IReadOnlyDictionary<string, object?> parameters, CancellationToken ct)
    {
        await using var conn = new SqlConnection(connection.ConnectionString(database));
        try
        {
            await conn.OpenAsync(ct);
        }
        catch (SqlException e)
        {
            throw new ConnectionFailedException(ConnectionErrors.Describe(e), e);
        }

        var (expanded, values) = SqlParameters.Expand(sql, parameters);
        await using var cmd = new SqlCommand(expanded, conn) { CommandTimeout = TimeoutSeconds };
        foreach (var (name, value) in values) cmd.Parameters.AddWithValue(name, value);

        try
        {
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            var rows = new List<IReadOnlyDictionary<string, object?>>();
            while (await reader.ReadAsync(ct))
            {
                var row = new Dictionary<string, object?>(reader.FieldCount);
                for (var i = 0; i < reader.FieldCount; i++)
                    row[reader.GetName(i)] = SqlValues.Normalize(reader.GetValue(i));
                rows.Add(row);
            }
            return rows;
        }
        catch (SqlException e) when (!ct.IsCancellationRequested)
        {
            throw new QueryFailedException(QueryError(e), e);
        }
    }

    static string QueryError(SqlException e) => e.Number == -2
        ? "El reporte tardó demasiado y se canceló. Prueba con un rango de fechas más corto."
        : $"El reporte falló en la base de datos: {e.Message}";
}
