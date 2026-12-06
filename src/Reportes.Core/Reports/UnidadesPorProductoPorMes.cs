namespace Reportes.Core.Reports;

/// <summary>Units sold of each product by month, with today's stock next to them.</summary>
public sealed class UnidadesPorProductoPorMes : Report
{
    public override string Id => "unidades_por_producto_por_mes";
    public override string Title => "Unidades x Producto x Mes";
    public override string Description => "Unidades vendidas de cada producto, mes por mes.";
    public override IReadOnlyList<ReportFilter> Filters =>
    [
        ReportFilter.DateRange, ReportFilter.ProductName, ReportFilter.CustomerName,
        ReportFilter.Branch,
    ];

    const string Sql = """
        SELECT p.CNOMBREPRODUCTO, p.CCODIGOPRODUCTO,
          DATEFROMPARTS(YEAR(m.CFECHA), MONTH(m.CFECHA), 1) AS MONTH_START,
          SUM(m.CUNIDADES) AS UNIDADES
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

    static readonly Column StockColumn =
        new("Existencia", "Existencia actual", ColumnFormat.Number);

    public override async Task<ReportResult> RunAsync(
        IQueryRunner db, CompanyConfig config, FilterParams filters, CancellationToken ct)
    {
        var sales = await db.QueryAsync(Sql, Parameters(filters, config.SalesConcepts), ct);
        var pivot = Pivot.Build(
            sales.Select(r => new PivotRow<DateOnly>(
                [Text(r["CNOMBREPRODUCTO"]), Text(r["CCODIGOPRODUCTO"])],
                Month(r["MONTH_START"]), Amount(r["UNIDADES"]))),
            ["Producto", "Código"], ColumnFormat.Number, CellFormat.MonthLabel);

        var stock = await CurrentStockAsync(db, config, filters, ct);
        var rows = pivot.Rows
            .Select(r => (object?[])[.. r, stock.GetValueOrDefault((string)r[1]!)])
            .ToList();
        return new ReportResult(
            [.. pivot.Columns, StockColumn], rows,
            [.. pivot.TotalsRow!, rows.Sum(r => Amount(r[^1]))]);
    }

    // Today's stock per product code: the chosen branch's, or all branches together.
    static async Task<Dictionary<string, decimal>> CurrentStockAsync(
        IQueryRunner db, CompanyConfig config, FilterParams filters, CancellationToken ct)
    {
        var stock = await StockQuery.LoadAsync(
            db, config.Branches, filters.Product, null, filters.Today, ct);
        return stock
            .Where(s => filters.BranchId is null || s.WarehouseId == filters.BranchId)
            .GroupBy(s => s.Code, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Sum(s => Cents(s.Units)), StringComparer.Ordinal);
    }
}
