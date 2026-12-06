namespace Reportes.Core.Reports;

/// <summary>Customers by month, summing each invoice's net amount.</summary>
public sealed class VentasPorClientePorMes : Report
{
    public override string Id => "ventas_por_cliente_por_mes";
    public override string Title => "$ x Cliente x Mes";
    public override string Description => "Cuánto compró cada cliente, mes por mes.";
    public override IReadOnlyList<ReportFilter> Filters =>
        [ReportFilter.DateRange, ReportFilter.CustomerName, ReportFilter.Branch];

    // Amounts are per document, so a branch counts a document with any line in that warehouse.
    const string Sql = """
        SELECT c.CRAZONSOCIAL, c.CCODIGOCLIENTE,
          DATEFROMPARTS(YEAR(d.CFECHA), MONTH(d.CFECHA), 1) AS MONTH_START,
          SUM(d.CNETO) AS IMPORTE
        FROM dbo.admDocumentos d
        INNER JOIN dbo.admClientes c ON d.CIDCLIENTEPROVEEDOR = c.CIDCLIENTEPROVEEDOR
        WHERE d.CIDCONCEPTODOCUMENTO IN (@conceptos)
          AND d.CCANCELADO = 0
          AND d.CFECHA >= @desde
          AND d.CFECHA < DATEADD(day, 1, @hasta)
          AND (@cliente IS NULL OR c.CRAZONSOCIAL LIKE CONCAT(@cliente, '%'))
          AND (@sucursal IS NULL OR EXISTS (
            SELECT 1 FROM dbo.admMovimientos m
            WHERE m.CIDDOCUMENTO = d.CIDDOCUMENTO AND m.CIDALMACEN = @sucursal))
        GROUP BY c.CRAZONSOCIAL, c.CCODIGOCLIENTE, YEAR(d.CFECHA), MONTH(d.CFECHA)
        """;

    public override async Task<ReportResult> RunAsync(
        IQueryRunner db, CompanyConfig config, FilterParams filters, CancellationToken ct)
    {
        var rows = await db.QueryAsync(Sql, Parameters(filters, config.SalesConcepts), ct);
        return Pivot.Build(
            rows.Select(r => new PivotRow<DateOnly>(
                [Text(r["CRAZONSOCIAL"]), Text(r["CCODIGOCLIENTE"])],
                Month(r["MONTH_START"]), Amount(r["IMPORTE"]))),
            ["Cliente", "Código"], ColumnFormat.Money, CellFormat.MonthLabel);
    }
}
