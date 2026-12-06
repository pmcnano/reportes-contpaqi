namespace Reportes.Core;

public sealed record DatePreset(string Label, DateOnly Start, DateOnly End);

/// <summary>The quick ranges above the date filters.</summary>
public static class DatePresets
{
    public static IReadOnlyList<DatePreset> For(DateOnly today)
    {
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var yearStart = new DateOnly(today.Year, 1, 1);
        return
        [
            new("Este mes", monthStart, today),
            new("Mes anterior", monthStart.AddMonths(-1), monthStart.AddDays(-1)),
            new("Últimos 12 meses", monthStart.AddMonths(-11), today),
            new("Este año", yearStart, today),
            new("Año anterior", yearStart.AddYears(-1), yearStart.AddDays(-1)),
        ];
    }
}
