namespace Reportes.Core;

/// <summary>
/// Runs a report's SQL against the company database. Parameters are named without "@"; a list
/// value expands for IN (@name). Numbers come back as decimal, NULL as null.
/// </summary>
public interface IQueryRunner
{
    Task<IReadOnlyList<IReadOnlyDictionary<string, object?>>> QueryAsync(
        string sql, IReadOnlyDictionary<string, object?> parameters, CancellationToken ct);
}
