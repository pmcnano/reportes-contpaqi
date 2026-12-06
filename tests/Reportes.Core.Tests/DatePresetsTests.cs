using Reportes.Core;

namespace Reportes.Core.Tests;

public class DatePresetsTests
{
    [Fact]
    public void BuildsRangesRelativeToToday()
    {
        var presets = DatePresets.For(new DateOnly(2026, 3, 15))
            .ToDictionary(p => p.Label, p => (p.Start, p.End));

        Assert.Equal(
            new Dictionary<string, (DateOnly, DateOnly)>
            {
                ["Este mes"] = (new(2026, 3, 1), new(2026, 3, 15)),
                ["Mes anterior"] = (new(2026, 2, 1), new(2026, 2, 28)),
                ["Últimos 12 meses"] = (new(2025, 4, 1), new(2026, 3, 15)),
                ["Este año"] = (new(2026, 1, 1), new(2026, 3, 15)),
                ["Año anterior"] = (new(2025, 1, 1), new(2025, 12, 31)),
            },
            presets);
    }

    [Fact]
    public void KeepsTheWebAppsOrder() =>
        Assert.Equal(
            ["Este mes", "Mes anterior", "Últimos 12 meses", "Este año", "Año anterior"],
            DatePresets.For(new DateOnly(2026, 3, 15)).Select(p => p.Label));

    [Fact]
    public void PreviousMonthInJanuaryIsDecember()
    {
        var previous = DatePresets.For(new DateOnly(2026, 1, 10))
            .Single(p => p.Label == "Mes anterior");

        Assert.Equal(new DateOnly(2025, 12, 1), previous.Start);
        Assert.Equal(new DateOnly(2025, 12, 31), previous.End);
    }
}
