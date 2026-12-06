namespace Reportes.Data;

/// <summary>A report's last filters, to reopen it as it was left.</summary>
public sealed record SavedFilters
{
    /// <summary>A quick range such as "Este año": its dates follow today.</summary>
    public string? Preset { get; init; }
    public DateOnly? StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    public string? Customer { get; init; }
    public string? Product { get; init; }
    public string? ProductCode { get; init; }
    public string? PartyCode { get; init; }
    public string? PartyName { get; init; }
    public int? BranchId { get; init; }
    public int? Year { get; init; }
    /// <summary>Null means today.</summary>
    public DateOnly? AsOfDate { get; init; }
    public bool IncludeZero { get; init; }
}
