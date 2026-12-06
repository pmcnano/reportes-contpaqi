namespace Reportes.Core.Reports;

/// <summary>The 20 products with the most units sold in the period.</summary>
public sealed class TopProductos : Report
{
    public override string Id => "top_productos";
    public override string Title => "Top Productos";
    public override string Description =>
        "Los 20 productos con más unidades vendidas en el periodo.";
    public override ReportCategory Category => ReportCategory.Analysis;
    public override IReadOnlyList<ReportFilter> Filters =>
        [ReportFilter.DateRange, ReportFilter.CustomerName, ReportFilter.Branch];

    static readonly Column[] Columns =
    [
        new("rank", "#", ColumnFormat.Number),
        new("producto", "Producto"),
        new("codigo", "Código"),
        new("unidades", "Unidades", ColumnFormat.Number),
        new("importe", "Importe", ColumnFormat.Money),
    ];

    const string Sql = """
        SELECT TOP 20 p.CNOMBREPRODUCTO, p.CCODIGOPRODUCTO,
          SUM(m.CUNIDADES) AS UNIDADES, SUM(m.CNETO) AS IMPORTE
        FROM dbo.admMovimientos m
        INNER JOIN dbo.admDocumentos d ON m.CIDDOCUMENTO = d.CIDDOCUMENTO
        INNER JOIN dbo.admProductos p ON m.CIDPRODUCTO = p.CIDPRODUCTO
        INNER JOIN dbo.admClientes c ON d.CIDCLIENTEPROVEEDOR = c.CIDCLIENTEPROVEEDOR
        WHERE d.CIDCONCEPTODOCUMENTO IN (@conceptos)
          AND d.CCANCELADO = 0
          AND m.CFECHA >= @desde
          AND m.CFECHA < DATEADD(day, 1, @hasta)
          AND (@cliente IS NULL OR c.CRAZONSOCIAL LIKE CONCAT(@cliente, '%'))
          AND (@sucursal IS NULL OR m.CIDALMACEN = @sucursal)
        GROUP BY p.CNOMBREPRODUCTO, p.CCODIGOPRODUCTO
        ORDER BY SUM(m.CUNIDADES) DESC
        """;

    public override async Task<ReportResult> RunAsync(
        IQueryRunner db, CompanyConfig config, FilterParams filters, CancellationToken ct)
    {
        var rows = await db.QueryAsync(Sql, Parameters(filters, config.SalesConcepts), ct);
        return new ReportResult(Columns, rows.Select((r, i) => new object?[]
        {
            (decimal)(i + 1), r["CNOMBREPRODUCTO"], r["CCODIGOPRODUCTO"],
            Amount(r["UNIDADES"]), Amount(r["IMPORTE"]),
        }).ToList());
    }
}
