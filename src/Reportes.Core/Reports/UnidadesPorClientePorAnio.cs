namespace Reportes.Core.Reports;

/// <summary>One customer's products by year, all time.</summary>
public sealed class UnidadesPorClientePorAnio : Report
{
    public override string Id => "unidades_por_cliente_por_anio";
    public override string Title => "Unidades x Cliente x Año";
    public override string Description =>
        "Historial de unidades por producto de un cliente, año por año.";
    public override IReadOnlyList<ReportFilter> Filters =>
        [ReportFilter.CustomerSearch, ReportFilter.Branch];

    const string Sql = """
        SELECT p.CNOMBREPRODUCTO, p.CCODIGOPRODUCTO, YEAR(m.CFECHA) AS ANIO,
          SUM(m.CUNIDADES) AS UNIDADES
        FROM dbo.admMovimientos m
        INNER JOIN dbo.admDocumentos d ON m.CIDDOCUMENTO = d.CIDDOCUMENTO
        INNER JOIN dbo.admProductos p ON m.CIDPRODUCTO = p.CIDPRODUCTO
        INNER JOIN dbo.admClientes cl ON d.CIDCLIENTEPROVEEDOR = cl.CIDCLIENTEPROVEEDOR
        WHERE d.CIDCONCEPTODOCUMENTO IN (@conceptos)
          AND d.CCANCELADO = 0
          AND cl.CCODIGOCLIENTE = @cliente_codigo
          AND (@sucursal IS NULL OR m.CIDALMACEN = @sucursal)
        GROUP BY p.CNOMBREPRODUCTO, p.CCODIGOPRODUCTO, YEAR(m.CFECHA)
        """;

    public override async Task<ReportResult> RunAsync(
        IQueryRunner db, CompanyConfig config, FilterParams filters, CancellationToken ct)
    {
        if (filters.CustomerCode is null) return Empty();

        var rows = await db.QueryAsync(Sql, Parameters(filters, config.SalesConcepts), ct);
        return Pivot.Build(
            rows.Select(r => new PivotRow<int>(
                [Text(r["CNOMBREPRODUCTO"]), Text(r["CCODIGOPRODUCTO"])],
                (int)Amount(r["ANIO"]), Amount(r["UNIDADES"]))),
            ["Producto", "Código"], ColumnFormat.Number);
    }
}
