namespace Reportes.Core.Reports;

/// <summary>One customer's products by month of one year, all twelve months shown.</summary>
public sealed class UnidadesPorClientePorMes : Report
{
    public override string Id => "unidades_por_cliente_por_mes";
    public override string Title => "Unidades x Cliente x Mes";
    public override string Description =>
        "Qué productos compró un cliente en el año y cuántas unidades por mes.";
    public override IReadOnlyList<ReportFilter> Filters =>
        [ReportFilter.CustomerSearch, ReportFilter.Year, ReportFilter.Branch];

    const string Sql = """
        SELECT p.CNOMBREPRODUCTO, p.CCODIGOPRODUCTO,
          DATEFROMPARTS(YEAR(m.CFECHA), MONTH(m.CFECHA), 1) AS MONTH_START,
          SUM(m.CUNIDADES) AS UNIDADES
        FROM dbo.admMovimientos m
        INNER JOIN dbo.admDocumentos d ON m.CIDDOCUMENTO = d.CIDDOCUMENTO
        INNER JOIN dbo.admProductos p ON m.CIDPRODUCTO = p.CIDPRODUCTO
        INNER JOIN dbo.admClientes cl ON d.CIDCLIENTEPROVEEDOR = cl.CIDCLIENTEPROVEEDOR
        WHERE d.CIDCONCEPTODOCUMENTO IN (@conceptos)
          AND d.CCANCELADO = 0
          AND YEAR(m.CFECHA) = @anio
          AND cl.CCODIGOCLIENTE = @cliente_codigo
          AND (@sucursal IS NULL OR m.CIDALMACEN = @sucursal)
        GROUP BY p.CNOMBREPRODUCTO, p.CCODIGOPRODUCTO, YEAR(m.CFECHA), MONTH(m.CFECHA)
        """;

    static readonly string[] MonthNames =
        ["Ene", "Feb", "Mar", "Abr", "May", "Jun", "Jul", "Ago", "Sep", "Oct", "Nov", "Dic"];

    public override async Task<ReportResult> RunAsync(
        IQueryRunner db, CompanyConfig config, FilterParams filters, CancellationToken ct)
    {
        if (filters.CustomerCode is null) return Empty();

        var parameters = Parameters(filters, config.SalesConcepts);
        var year = (int)parameters["anio"]!;
        var rows = await db.QueryAsync(Sql, parameters, ct);
        DateOnly[] months = [.. Enumerable.Range(1, 12).Select(m => new DateOnly(year, m, 1))];
        return Pivot.Build(
            rows.Select(r => new PivotRow<DateOnly>(
                [Text(r["CNOMBREPRODUCTO"]), Text(r["CCODIGOPRODUCTO"])],
                Month(r["MONTH_START"]), Amount(r["UNIDADES"]))),
            ["Producto", "Código"], ColumnFormat.Number, m => MonthNames[m.Month - 1], months);
    }
}
