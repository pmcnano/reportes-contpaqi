namespace Reportes.Core;

/// <summary>A customer or supplier (admClientes), known by code: names repeat.</summary>
public sealed record Party(string Code, string Name)
{
    public override string ToString() => $"{Name} ({Code})";
}

public static class PartyDirectory
{
    const string Sql = """
        SELECT TOP 20 CCODIGOCLIENTE, CRAZONSOCIAL
        FROM dbo.admClientes
        WHERE (CRAZONSOCIAL LIKE CONCAT('%', @q, '%') OR CCODIGOCLIENTE LIKE CONCAT(@q, '%'))
        """;

    // CTIPOCLIENTE 2 = proveedor, 3 = cliente y proveedor.
    const string SuppliersOnly = " AND CTIPOCLIENTE IN (2, 3)";
    const string Order = " ORDER BY CRAZONSOCIAL, CCODIGOCLIENTE";

    /// <summary>Up to 20 matches by name (anywhere) or code (from the start).</summary>
    public static async Task<IReadOnlyList<Party>> SearchAsync(
        IQueryRunner db, string term, bool suppliers, CancellationToken ct)
    {
        term = term.Trim();
        if (term.Length < 2) return [];

        var sql = Sql + (suppliers ? SuppliersOnly : "") + Order;
        var rows = await db.QueryAsync(sql, new Dictionary<string, object?> { ["q"] = term }, ct);
        return rows
            .Select(r => new Party(
                (r["CCODIGOCLIENTE"] as string)?.Trim() ?? "",
                (r["CRAZONSOCIAL"] as string)?.Trim() ?? ""))
            .ToList();
    }
}
