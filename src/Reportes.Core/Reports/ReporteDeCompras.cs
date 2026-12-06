namespace Reportes.Core.Reports;

/// <summary>
/// One row per purchase line, like CONTPAQi's "Análisis de Precios por Proveedor".
/// </summary>
public sealed class ReporteDeCompras : Report
{
    public override string Id => "reporte_de_compras";
    public override string Title => "Reporte de Compras";
    public override string Description =>
        "Cada partida comprada con proveedor, folio, precio e importe.";
    public override IReadOnlyList<ReportFilter> Filters =>
        [ReportFilter.DateRange, ReportFilter.SupplierSearch, ReportFilter.Branch];

    static readonly Column[] Columns =
    [
        new("CCODIGOPRODUCTO", "Código Producto"),
        new("CNOMBREPRODUCTO", "Nombre Producto"),
        new("CCODIGOCLIENTE", "Código Proveedor"),
        new("CRAZONSOCIAL", "Proveedor"),
        new("CFECHA", "Fecha", ColumnFormat.Date),
        new("FOLIO_SERIE", "Folio-Serie"),
        new("CDIASCREDITOPROVEEDOR", "Días", ColumnFormat.Number),
        new("CCODIGOALMACEN", "Cód. Almacén"),
        new("CNOMBREALMACEN", "Almacén"),
        new("CNOMBRECONCEPTO", "Concepto"),
        new("CNOMBREMONEDA", "Moneda"),
        new("CPRECIO", "Precio Unitario", ColumnFormat.Money),
        new("CUNIDADES", "Cantidad", ColumnFormat.Number),
        new("CDESCUENTO1", "Descuento", ColumnFormat.Money),
        new("CNETO", "Importe", ColumnFormat.Money),
    ];

    static readonly HashSet<string> TotaledKeys = ["CUNIDADES", "CDESCUENTO1", "CNETO"];

    const string Sql = """
        SELECT
          p.CCODIGOPRODUCTO, p.CNOMBREPRODUCTO, c.CCODIGOCLIENTE, c.CRAZONSOCIAL, m.CFECHA,
          CONCAT(d.CFOLIO, ' ', d.CSERIEDOCUMENTO) AS FOLIO_SERIE,
          c.CDIASCREDITOPROVEEDOR, a.CCODIGOALMACEN, a.CNOMBREALMACEN, co.CNOMBRECONCEPTO,
          mo.CNOMBREMONEDA, m.CPRECIO, m.CUNIDADES, m.CDESCUENTO1, m.CNETO
        FROM dbo.admMovimientos m
        INNER JOIN dbo.admDocumentos d ON m.CIDDOCUMENTO = d.CIDDOCUMENTO
        INNER JOIN dbo.admConceptos co ON d.CIDCONCEPTODOCUMENTO = co.CIDCONCEPTODOCUMENTO
        INNER JOIN dbo.admProductos p ON m.CIDPRODUCTO = p.CIDPRODUCTO
        INNER JOIN dbo.admClientes c ON d.CIDCLIENTEPROVEEDOR = c.CIDCLIENTEPROVEEDOR
        LEFT JOIN dbo.admAlmacenes a ON m.CIDALMACEN = a.CIDALMACEN
        LEFT JOIN dbo.admMonedas mo ON d.CIDMONEDA = mo.CIDMONEDA
        WHERE d.CIDCONCEPTODOCUMENTO IN (@conceptos)
          AND d.CCANCELADO = 0
          AND m.CFECHA >= @desde
          AND m.CFECHA < DATEADD(day, 1, @hasta)
          AND (@proveedor_codigo IS NULL OR c.CCODIGOCLIENTE = @proveedor_codigo)
          AND (@sucursal IS NULL OR m.CIDALMACEN = @sucursal)
        ORDER BY m.CFECHA DESC, d.CFOLIO DESC, d.CIDDOCUMENTO DESC, m.CIDMOVIMIENTO
        """;

    public override async Task<ReportResult> RunAsync(
        IQueryRunner db, CompanyConfig config, FilterParams filters, CancellationToken ct)
    {
        var rows = (await db.QueryAsync(Sql, Parameters(filters, config.PurchaseConcepts), ct))
            .Select(r => Columns.Select(c => r[c.Key]).ToArray())
            .ToList();
        object?[] totals =
        [
            .. Columns.Select((c, i) =>
                i == 0 ? "Total"
                : TotaledKeys.Contains(c.Key) ? Cents(rows.Sum(r => Amount(r[i])))
                : (object?)null),
        ];
        return new ReportResult(Columns, rows, totals);
    }
}
