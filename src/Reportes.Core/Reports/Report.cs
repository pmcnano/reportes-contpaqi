namespace Reportes.Core.Reports;

public enum ReportFilter
{
    DateRange, CustomerName, ProductName, ProductCode, CustomerSearch, SupplierSearch, Year,
    Branch, AsOfDate, IncludeZero,
}

public enum ReportCategory { Standard, Analysis }

public abstract class Report
{
    public abstract string Id { get; }
    public abstract string Title { get; }
    public abstract string Description { get; }
    public virtual ReportCategory Category => ReportCategory.Standard;
    public abstract IReadOnlyList<ReportFilter> Filters { get; }

    public abstract Task<ReportResult> RunAsync(
        IQueryRunner db, CompanyConfig config, FilterParams filters, CancellationToken ct);

    /// <summary>
    /// Every filter as a named SQL parameter; each report's SQL uses the ones it needs.
    /// </summary>
    protected static Dictionary<string, object?> Parameters(
        FilterParams filters, IReadOnlyList<int> concepts) => new()
    {
        ["conceptos"] = concepts,
        ["desde"] = Day(filters.StartDate),
        ["hasta"] = Day(filters.EndDate),
        ["cliente"] = filters.Customer,
        ["producto"] = filters.Product,
        ["cliente_codigo"] = filters.CustomerCode,
        ["proveedor_codigo"] = filters.SupplierCode,
        ["anio"] = filters.Year ?? filters.EndDate.Year,
        ["sucursal"] = filters.BranchId,
    };

    protected static DateTime Day(DateOnly date) => date.ToDateTime(TimeOnly.MinValue);

    /// <summary>Totals to the cent.</summary>
    protected static decimal Cents(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    protected static string Text(object? value) => value as string ?? "";

    protected static decimal Amount(object? value) => value as decimal? ?? 0m;

    protected static DateOnly Month(object? value) =>
        value is DateTime d ? new DateOnly(d.Year, d.Month, 1) : default;

    protected static ReportResult Empty() => new([], []);
}
