namespace Reportes.Core.Reports;

/// <summary>Products by month, summing each line's net amount.</summary>
public sealed class VentasPorProductoPorMes : Report
{
    public override string Id => "ventas_por_producto_por_mes";
    public override string Title => "$ x Producto x Mes";
    public override string Description => "Importe vendido de cada producto, mes por mes.";
    public override ReportCategory Category => ReportCategory.Analysis;
    public override IReadOnlyList<ReportFilter> Filters =>
    [
        ReportFilter.DateRange, ReportFilter.ProductName, ReportFilter.CustomerName,
        ReportFilter.Branch,
    ];

    const string Sql = """
        SELECT p.CNOMBREPRODUCTO, p.CCODIGOPRODUCTO,
          DATEFROMPARTS(YEAR(m.CFECHA), MONTH(m.CFECHA), 1) AS MONTH_START,
          SUM(m.CNETO) AS IMPORTE
        FROM dbo.admMovimientos m
        INNER JOIN dbo.admDocumentos d ON m.CIDDOCUMENTO = d.CIDDOCUMENTO
        INNER JOIN dbo.admProductos p ON m.CIDPRODUCTO = p.CIDPRODUCTO
        INNER JOIN dbo.admClientes c ON d.CIDCLIENTEPROVEEDOR = c.CIDCLIENTEPROVEEDOR
        WHERE d.CIDCONCEPTODOCUMENTO IN (@conceptos)
          AND d.CCANCELADO = 0
          AND m.CFECHA >= @desde
          AND m.CFECHA < DATEADD(day, 1, @hasta)
          AND (@producto IS NULL OR p.CNOMBREPRODUCTO LIKE CONCAT(@producto, '%'))
          AND (@cliente IS NULL OR c.CRAZONSOCIAL LIKE CONCAT(@cliente, '%'))
          AND (@sucursal IS NULL OR m.CIDALMACEN = @sucursal)
        GROUP BY p.CNOMBREPRODUCTO, p.CCODIGOPRODUCTO, YEAR(m.CFECHA), MONTH(m.CFECHA)
        """;

    public override async Task<ReportResult> RunAsync(
        IQueryRunner db, CompanyConfig config, FilterParams filters, CancellationToken ct)
    {
        var rows = await db.QueryAsync(Sql, Parameters(filters, config.SalesConcepts), ct);
        return Pivot.Build(
            rows.Select(r => new PivotRow<DateOnly>(
                [Text(r["CNOMBREPRODUCTO"]), Text(r["CCODIGOPRODUCTO"])],
                Month(r["MONTH_START"]), Amount(r["IMPORTE"]))),
            ["Producto", "Código"], ColumnFormat.Money, CellFormat.MonthLabel);
    }
}
