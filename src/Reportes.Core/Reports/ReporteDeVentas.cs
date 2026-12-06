namespace Reportes.Core.Reports;

/// <summary>One row per invoice line, returns included as negative rows.</summary>
public sealed class ReporteDeVentas : Report
{
    public override string Id => "reporte_de_ventas";
    public override string Title => "Reporte de Ventas";
    public override string Description =>
        "Cada partida facturada con cliente, folio e importe (y devoluciones).";
    public override IReadOnlyList<ReportFilter> Filters =>
        [ReportFilter.DateRange, ReportFilter.CustomerName, ReportFilter.Branch];

    static readonly Column[] Columns =
    [
        new("CCODIGOPRODUCTO", "Código Producto"),
        new("CNOMBREPRODUCTO", "Nombre Producto"),
        new("CCODIGOCLIENTE", "Código Cliente"),
        new("CRAZONSOCIAL", "Razón Social"),
        new("CFECHA", "Fecha", ColumnFormat.Date),
        new("FOLIO_SERIE", "Folio-Serie"),
        new("CDIASCREDITOCLIENTE", "Días", ColumnFormat.Number),
        new("CCODIGOALMACEN", "Cód. Almacén"),
        new("CNOMBREALMACEN", "Almacén"),
        new("CNOMBRECONCEPTO", "Concepto"),
        new("CNOMBREMONEDA", "Moneda"),
        new("CPRECIO", "Precio Unitario", ColumnFormat.Money),
        new("CUNIDADES", "Cantidad", ColumnFormat.Number),
        new("CDESCUENTO1", "Descuento", ColumnFormat.Money),
        new("CNETO", "Importe", ColumnFormat.Money),
    ];

    // CONTPAQi stores returns as positive amounts; they take sales away.
    static readonly HashSet<string> SignedKeys = ["CUNIDADES", "CDESCUENTO1", "CNETO"];

    const string Sql = """
        SELECT
          p.CCODIGOPRODUCTO, p.CNOMBREPRODUCTO, c.CCODIGOCLIENTE, c.CRAZONSOCIAL, m.CFECHA,
          CONCAT(d.CFOLIO, ' ', d.CSERIEDOCUMENTO) AS FOLIO_SERIE,
          c.CDIASCREDITOCLIENTE, a.CCODIGOALMACEN, a.CNOMBREALMACEN, co.CNOMBRECONCEPTO,
          mo.CNOMBREMONEDA, m.CPRECIO, m.CUNIDADES, m.CDESCUENTO1, m.CNETO,
          d.CIDCONCEPTODOCUMENTO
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
          AND (@cliente IS NULL OR c.CRAZONSOCIAL LIKE CONCAT(@cliente, '%'))
          AND (@sucursal IS NULL OR m.CIDALMACEN = @sucursal)
        ORDER BY m.CFECHA DESC, d.CFOLIO DESC, d.CIDDOCUMENTO DESC, m.CIDMOVIMIENTO
        """;

    public override async Task<ReportResult> RunAsync(
        IQueryRunner db, CompanyConfig config, FilterParams filters, CancellationToken ct)
    {
        var parameters = Parameters(filters, config.DetailConcepts);
        var negative = config.NegativeConcepts.ToHashSet();

        var rows = (await db.QueryAsync(Sql, parameters, ct))
            .Select(r => Row(r, IsNegative(r, negative)))
            .ToList();
        return new ReportResult(Columns, rows, Totals(rows));
    }

    static bool IsNegative(IReadOnlyDictionary<string, object?> row, HashSet<int> negative) =>
        row["CIDCONCEPTODOCUMENTO"] is decimal id && negative.Contains((int)id);

    static object?[] Row(IReadOnlyDictionary<string, object?> row, bool negative) =>
        Columns.Select(c => negative && SignedKeys.Contains(c.Key) && row[c.Key] is decimal d
            ? -d
            : row[c.Key]).ToArray();

    static object?[] Totals(List<object?[]> rows) =>
        Columns.Select((c, i) =>
            i == 0 ? "Total"
            : SignedKeys.Contains(c.Key) ? Cents(rows.Sum(r => r[i] as decimal? ?? 0m))
            : (object?)null).ToArray();
}
