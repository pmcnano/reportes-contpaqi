namespace Reportes.Core;

/// <summary>Every filter any report can show; each report reads only the ones it uses.</summary>
public sealed record FilterParams
{
    public required DateOnly StartDate { get; init; }
    public required DateOnly EndDate { get; init; }
    public string? Product { get; init => field = Clean(value); }
    public string? ProductCode { get; init => field = Clean(value); }
    public string? Customer { get; init => field = Clean(value); }
    public string? CustomerCode { get; init => field = Clean(value); }
    public string? SupplierCode { get; init => field = Clean(value); }
    /// <summary>A branch is a warehouse: its CIDALMACEN, or null for all branches.</summary>
    public int? BranchId { get; init; }
    public int? Year { get; init; }
    public DateOnly? AsOfDate { get; init; }
    public bool IncludeZero { get; init; }

    /// <summary>For "right now" figures such as current stock; tests fix it.</summary>
    public DateOnly Today { get; init; } = DateOnly.FromDateTime(DateTime.Today);

    public static FilterParams Default(DateOnly today) =>
        new() { StartDate = new DateOnly(today.Year, 1, 1), EndDate = today, Today = today };

    const string DateRangeError = "«Hasta» es anterior a «Desde»: revisa el rango de fechas.";

    public string? Error => EndDate < StartDate ? DateRangeError : null;

    /// <summary>Used in export file names.</summary>
    public string Slug =>
        Year?.ToString() ?? $"{StartDate:yyyyMMdd}-{EndDate:yyyyMMdd}";

    static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
