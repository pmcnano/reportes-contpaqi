using System.Globalization;
using Reportes.Core;

namespace Reportes.Core.Tests;

public class PivotTests
{
    static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    static PivotRow<DateOnly> Row(string cliente, int month, decimal total) =>
        new([cliente], new DateOnly(2026, month, 1), total);

    readonly PivotRow<DateOnly>[] rows =
    [
        Row("ACME", 1, 100),
        Row("ACME", 2, 200),
        Row("BETA", 1, 50),
        Row("BETA", 3, 75),
    ];

    static string[] Labels(ReportResult result) => result.Columns.Select(c => c.Label).ToArray();

    [Fact]
    public void PivotsColumnValuesIntoSortedColumnsWithRowTotals()
    {
        var result = Pivot.Build(
            rows, ["Cliente"], ColumnFormat.Money, d => d.ToString("MMM yyyy", Invariant));

        Assert.Equal(["Cliente", "Jan 2026", "Feb 2026", "Mar 2026", "Total"], Labels(result));
        Assert.Equal(2, result.Rows.Count);
        Assert.Equal(["ACME", 100m, 200m, 0m, 300m], result.Rows[0]);
        Assert.Equal(["BETA", 50m, 0m, 75m, 125m], result.Rows[1]);
    }

    [Fact]
    public void ComputesAGrandTotalsRow()
    {
        var result = Pivot.Build(rows, ["Cliente"], ColumnFormat.Money);

        Assert.Equal(["Total", 150m, 200m, 75m, 425m], result.TotalsRow);
    }

    [Fact]
    public void LabelColumnsAreTextAndValueColumnsUseTheValueFormat()
    {
        var result = Pivot.Build(rows, ["Cliente"], ColumnFormat.Number);

        Assert.Equal(
            [ColumnFormat.Text, .. Enumerable.Repeat(ColumnFormat.Number, 4)],
            result.Columns.Select(c => c.Format));
    }

    [Fact]
    public void ForcedColumnsAppearEvenWithoutData()
    {
        PivotRow<DateOnly>[] sparse = [new(["AGUA"], new DateOnly(2026, 1, 1), 5)];
        DateOnly[] allMonths = [new(2026, 1, 1), new(2026, 2, 1), new(2026, 3, 1)];

        var result = Pivot.Build(
            sparse, ["Producto"], ColumnFormat.Number, d => d.ToString("MMM", Invariant),
            allMonths);

        Assert.Equal(["Producto", "Jan", "Feb", "Mar", "Total"], Labels(result));
        Assert.Equal(["AGUA", 5m, 0m, 0m, 5m], result.Rows[0]);
    }

    [Fact]
    public void EmptyInputGivesOnlyLabelAndTotalColumns()
    {
        var result = Pivot.Build(Array.Empty<PivotRow<int>>(), ["X"], ColumnFormat.Number);

        Assert.Empty(result.Rows);
        Assert.Equal(["X", "Total"], Labels(result));
        Assert.Equal(["Total", 0m], result.TotalsRow);
    }

    [Fact]
    public void EmitsOneLabelColumnPerKeyAndKeepsSameNamedRowsApart()
    {
        PivotRow<int>[] dupes =
            [new(["ALIMENTOS ABC", "521"], 1, 10), new(["ALIMENTOS ABC", "P12"], 1, 4)];

        var result = Pivot.Build(dupes, ["Cliente", "Código"], ColumnFormat.Number);

        Assert.Equal(["Cliente", "Código", "1", "Total"], Labels(result));
        Assert.Equal(["ALIMENTOS ABC", "521", 10m, 10m], result.Rows[0]);
        Assert.Equal(["ALIMENTOS ABC", "P12", 4m, 4m], result.Rows[1]);
        Assert.Equal(["Total", "", 14m, 14m], result.TotalsRow);
    }

    // SQL GROUP BY should make (row, column) unique; summing keeps a stray duplicate visible.
    [Fact]
    public void SumsDuplicateCells()
    {
        PivotRow<int>[] dupes = [new(["A"], 1, 10), new(["A"], 1, 5)];

        var result = Pivot.Build(dupes, ["X"], ColumnFormat.Number);

        Assert.Equal(["A", 15m, 15m], result.Rows[0]);
    }
}
