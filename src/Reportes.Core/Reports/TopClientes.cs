namespace Reportes.Core.Reports;

/// <summary>The 20 customers with the highest net sales in the period.</summary>
public sealed class TopClientes : Report
{
    public override string Id => "top_clientes";
    public override string Title => "Top Clientes";
    public override string Description => "Los 20 clientes que más compraron en el periodo.";
    public override ReportCategory Category => ReportCategory.Analysis;
    public override IReadOnlyList<ReportFilter> Filters =>
        [ReportFilter.DateRange, ReportFilter.Branch];

    static readonly Column[] Columns =
    [
        new("rank", "#", ColumnFormat.Number),
        new("cliente", "Cliente"),
        new("codigo", "Código"),
        new("importe", "Importe", ColumnFormat.Money),
    ];

    // CTIPOCLIENTE 1 = cliente, 3 = cliente y proveedor.
    const string Sql = """
        SELECT TOP 20 c.CRAZONSOCIAL, c.CCODIGOCLIENTE, SUM(d.CNETO) AS IMPORTE
        FROM dbo.admDocumentos d
        INNER JOIN dbo.admClientes c ON d.CIDCLIENTEPROVEEDOR = c.CIDCLIENTEPROVEEDOR
        WHERE d.CIDCONCEPTODOCUMENTO IN (@conceptos)
          AND d.CCANCELADO = 0
          AND d.CFECHA >= @desde
          AND d.CFECHA < DATEADD(day, 1, @hasta)
          AND c.CTIPOCLIENTE IN (1, 3)
          AND (@sucursal IS NULL OR EXISTS (
            SELECT 1 FROM dbo.admMovimientos m
            WHERE m.CIDDOCUMENTO = d.CIDDOCUMENTO AND m.CIDALMACEN = @sucursal))
        GROUP BY c.CRAZONSOCIAL, c.CCODIGOCLIENTE
        ORDER BY SUM(d.CNETO) DESC
        """;

    public override async Task<ReportResult> RunAsync(
        IQueryRunner db, CompanyConfig config, FilterParams filters, CancellationToken ct)
    {
        var rows = await db.QueryAsync(Sql, Parameters(filters, config.SalesConcepts), ct);
        return new ReportResult(Columns, rows.Select((r, i) => new object?[]
        {
            (decimal)(i + 1), r["CRAZONSOCIAL"], r["CCODIGOCLIENTE"], Amount(r["IMPORTE"]),
        }).ToList());
    }
}
