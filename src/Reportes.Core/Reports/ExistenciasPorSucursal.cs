namespace Reportes.Core.Reports;

/// <summary>Stock per product with one column per branch, unit cost and inventory value.</summary>
public sealed class ExistenciasPorSucursal : Report
{
    public override string Id => "existencias_por_sucursal";
    public override string Title => "Existencias x Producto x Sucursal";
    public override string Description =>
        "Existencia por producto en cada sucursal, con valor del inventario.";
    public override IReadOnlyList<ReportFilter> Filters =>
    [
        ReportFilter.ProductName, ReportFilter.ProductCode, ReportFilter.AsOfDate,
        ReportFilter.IncludeZero,
    ];

    public override async Task<ReportResult> RunAsync(
        IQueryRunner db, CompanyConfig config, FilterParams filters, CancellationToken ct)
    {
        var branches = config.Branches;
        var stock = await StockQuery.LoadAsync(
            db, branches, filters.Product, filters.ProductCode, filters.AsOfDate ?? filters.Today,
            ct);

        var rows = stock
            .GroupBy(s => s.Code, StringComparer.Ordinal)
            .Select(g => Row(g.Key, g.ToList(), branches))
            .Where(r => filters.IncludeZero || (decimal)r[2 + branches.Count]! != 0)
            .OrderBy(r => (string)r[1]!, StringComparer.Ordinal)
            .ThenBy(r => (string)r[0]!, StringComparer.Ordinal)
            .ToList();

        Column[] columns =
        [
            new("CODIGO", "Código"),
            new("PRODUCTO", "Producto"),
            .. branches.Select(b =>
                new Column($"ALMACEN_{b.WarehouseId}", b.Name, ColumnFormat.Number)),
            new("TOTAL", "Total", ColumnFormat.Number),
            new("COSTO", "Costo unitario", ColumnFormat.Money),
            new("VALOR", "Valor total", ColumnFormat.Money),
        ];
        object?[] totals =
        [
            "Total", "",
            .. Enumerable.Range(2, branches.Count + 1)
                .Select(i => (object?)rows.Sum(r => Amount(r[i]))),
            null,
            rows.Sum(r => Amount(r[^1])),
        ];
        return new ReportResult(columns, rows, totals);
    }

    static object?[] Row(string code, List<StockRow> group, IReadOnlyList<Branch> branches)
    {
        var byBranch = branches
            .Select(b => group.FirstOrDefault(s => s.WarehouseId == b.WarehouseId)?.Units ?? 0)
            .Select(Cents)
            .ToList();
        var total = byBranch.Sum();
        // Weighted across branches: all purchases' cost over all purchased units.
        var inUnits = group.Sum(s => s.InUnits);
        var unitCost = inUnits == 0 ? 0 : Cents(group.Sum(s => s.InCost) / inUnits);
        return
        [
            code, group[0].Name, .. byBranch.Cast<object?>(), total, unitCost,
            Cents(total * unitCost),
        ];
    }
}
