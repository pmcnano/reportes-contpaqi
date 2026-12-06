using Reportes.Core;

namespace Reportes.Data;

/// <summary>Reads what the default company configuration is detected from.</summary>
public static class CompanyCatalog
{
    const string ConceptsSql = """
        SELECT c.CIDCONCEPTODOCUMENTO, c.CNOMBRECONCEPTO, c.CIDDOCUMENTODE, dm.CNATURALEZA,
          c.CCARTAPOR, dm.CDESCRIPCION,
          COUNT(d.CIDDOCUMENTO) AS DOCS,
          SUM(CASE WHEN d.CTOTAL <> 0 THEN 1 ELSE 0 END) AS DOCS_CON_IMPORTE
        FROM dbo.admConceptos c
        INNER JOIN dbo.admDocumentosModelo dm ON dm.CIDDOCUMENTODE = c.CIDDOCUMENTODE
        LEFT JOIN dbo.admDocumentos d
          ON d.CIDCONCEPTODOCUMENTO = c.CIDCONCEPTODOCUMENTO AND d.CCANCELADO = 0
        GROUP BY c.CIDCONCEPTODOCUMENTO, c.CNOMBRECONCEPTO, c.CIDDOCUMENTODE, dm.CNATURALEZA,
          c.CCARTAPOR, dm.CDESCRIPCION
        """;

    const string WarehousesSql = """
        SELECT a.CIDALMACEN, a.CNOMBREALMACEN,
          (SELECT COUNT(*)
           FROM dbo.admMovimientos m
           INNER JOIN dbo.admDocumentos d ON d.CIDDOCUMENTO = m.CIDDOCUMENTO
           WHERE m.CIDALMACEN = a.CIDALMACEN AND d.CIDDOCUMENTODE = @factura
             AND d.CCANCELADO = 0 AND m.CFECHA >= DATEADD(year, -1, GETDATE())) AS LINEAS
        FROM dbo.admAlmacenes a
        WHERE a.CIDALMACEN > 0
        """;

    public static async Task<IReadOnlyList<ConceptStats>> ConceptsAsync(
        IQueryRunner db, CancellationToken ct) =>
        (await db.QueryAsync(ConceptsSql, new Dictionary<string, object?>(), ct))
            .Select(r => new ConceptStats(
                Int(r["CIDCONCEPTODOCUMENTO"]), Text(r["CNOMBRECONCEPTO"]),
                Int(r["CIDDOCUMENTODE"]), Int(r["CNATURALEZA"]),
                Int(r["DOCS"]), Int(r["DOCS_CON_IMPORTE"]))
            {
                IsWaybill = Int(r["CCARTAPOR"]) == 1,
                TypeName = Text(r["CDESCRIPCION"]),
            })
            .ToList();

    public static async Task<IReadOnlyList<WarehouseStats>> WarehousesAsync(
        IQueryRunner db, CancellationToken ct) =>
        (await db.QueryAsync(
            WarehousesSql,
            new Dictionary<string, object?> { ["factura"] = DocumentTypes.Invoice }, ct))
            .Select(r => new WarehouseStats(
                Int(r["CIDALMACEN"]), Text(r["CNOMBREALMACEN"]), Int(r["LINEAS"])))
            .ToList();

    public static async Task<CompanyConfig> DetectDefaultsAsync(
        IQueryRunner db, CancellationToken ct) =>
        CompanyConfigDefaults.Detect(await ConceptsAsync(db, ct), await WarehousesAsync(db, ct));

    static int Int(object? value) => value is decimal d ? (int)d : 0;
    static string Text(object? value) => (value as string)?.Trim() ?? "";
}
