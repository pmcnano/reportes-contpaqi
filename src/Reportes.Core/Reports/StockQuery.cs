namespace Reportes.Core.Reports;

/// <summary>One product's stock in one warehouse, with its cumulative purchases.</summary>
public sealed record StockRow(
    string Code, string Name, int WarehouseId, decimal Units, decimal InUnits, decimal InCost);

/// <summary>
/// Stock per product and warehouse at a cutoff, from CONTPAQi's admExistenciaCosto.
/// </summary>
/// <remarks>
/// Each product, warehouse and year has twelve period columns of entradas and salidas that are
/// cumulative year to date and already include the opening balance, so stock at the end of month
/// m is ENTRADAS{m} - SALIDAS{m}: one column, never a sum. Each product and warehouse uses its
/// latest year up to the cutoff, reading the cutoff month in the cutoff year and December in an
/// earlier one, since a product idle since then still carries that closing balance.
/// </remarks>
public static class StockQuery
{
    static string Pick(string column) =>
        "CASE m.eff_month "
        + string.Concat(
            Enumerable.Range(1, 12).Select(k => $"WHEN {k} THEN ec.C{column}PERIODO{k} "))
        + "END";

    static readonly string Sql = $"""
        WITH ex AS (
          SELECT ec.CIDPRODUCTO, ec.CIDALMACEN,
            ({Pick("ENTRADAS")}) - ({Pick("SALIDAS")}) AS EXISTENCIA,
            ({Pick("ENTRADAS")}) AS ENT_UNID,
            ({Pick("COSTOENTRADAS")}) AS ENT_COSTO,
            ROW_NUMBER() OVER (
              PARTITION BY ec.CIDPRODUCTO, ec.CIDALMACEN ORDER BY ej.CEJERCICIO DESC) AS RN
          FROM dbo.admExistenciaCosto ec
          INNER JOIN dbo.admEjercicios ej ON ec.CIDEJERCICIO = ej.CIDEJERCICIO
          CROSS APPLY (VALUES (
            CASE WHEN ej.CEJERCICIO < @anio_corte THEN 12 ELSE @mes_corte END)) AS m(eff_month)
          WHERE ec.CIDALMACEN IN (@almacenes)
            AND ej.CEJERCICIO <= @anio_corte
        )
        SELECT p.CCODIGOPRODUCTO AS CODIGO, p.CNOMBREPRODUCTO AS PRODUCTO, ex.CIDALMACEN,
          ex.EXISTENCIA, ex.ENT_UNID, ex.ENT_COSTO
        FROM ex
        INNER JOIN dbo.admProductos p ON ex.CIDPRODUCTO = p.CIDPRODUCTO
        WHERE ex.RN = 1
          AND (@producto IS NULL OR p.CNOMBREPRODUCTO LIKE CONCAT(@producto, '%'))
          AND (@codigo IS NULL OR p.CCODIGOPRODUCTO LIKE CONCAT(@codigo, '%'))
        ORDER BY p.CNOMBREPRODUCTO
        """;

    public static async Task<IReadOnlyList<StockRow>> LoadAsync(
        IQueryRunner db, IReadOnlyList<Branch> branches, string? product, string? code,
        DateOnly cutoff, CancellationToken ct)
    {
        var parameters = new Dictionary<string, object?>
        {
            ["almacenes"] = branches.Select(b => b.WarehouseId).ToArray(),
            ["anio_corte"] = cutoff.Year,
            ["mes_corte"] = cutoff.Month,
            ["producto"] = product,
            ["codigo"] = code,
        };
        return (await db.QueryAsync(Sql, parameters, ct))
            .Select(r => new StockRow(
                r["CODIGO"] as string ?? "", r["PRODUCTO"] as string ?? "",
                (int)(r["CIDALMACEN"] as decimal? ?? 0), r["EXISTENCIA"] as decimal? ?? 0,
                r["ENT_UNID"] as decimal? ?? 0, r["ENT_COSTO"] as decimal? ?? 0))
            .ToList();
    }
}
