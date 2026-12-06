using Reportes.Core;

namespace Reportes.Core.Tests;

public class CellFormatTests
{
    [Theory]
    [InlineData(1234.5, "$1,234.50")]
    [InlineData(0, "$0.00")]
    [InlineData(-1234567.891, "-$1,234,567.89")]
    public void FormatsMoneyWithPesoSignAndTwoDecimals(double value, string expected) =>
        Assert.Equal(expected, CellFormat.Display((decimal)value, ColumnFormat.Money));

    [Theory]
    [InlineData(1234567, "1,234,567")]
    [InlineData(1234.5, "1,234.5")]
    [InlineData(-3, "-3")]
    public void FormatsNumbersWithThousandsSeparatorsAndOnlyTheDecimalsTheyHave(
        double value, string expected) =>
        Assert.Equal(expected, CellFormat.Display((decimal)value, ColumnFormat.Number));

    [Fact]
    public void FormatsDatesDayFirst()
    {
        Assert.Equal("05/03/2026", CellFormat.Display(new DateOnly(2026, 3, 5), ColumnFormat.Date));
        var afternoon = new DateTime(2026, 3, 5, 14, 0, 0);
        Assert.Equal("05/03/2026", CellFormat.Display(afternoon, ColumnFormat.Date));
    }

    [Fact]
    public void ShowsNullAsEmpty() =>
        Assert.Equal("", CellFormat.Display(null, ColumnFormat.Money));

    [Fact]
    public void ShowsTextAsIs() =>
        Assert.Equal("ACME", CellFormat.Display("ACME", ColumnFormat.Text));

    [Fact]
    public void LeavesTextInANumberColumnAlone() =>
        Assert.Equal("Total", CellFormat.Display("Total", ColumnFormat.Money));

    // Pivots are mostly zeros; a faint dash lets the real values stand out.
    [Theory]
    [InlineData(ColumnFormat.Money)]
    [InlineData(ColumnFormat.Number)]
    public void TheGridShowsZeroAmountsAsADash(ColumnFormat format) =>
        Assert.Equal("–", CellFormat.Grid(0m, format));

    [Fact]
    public void TheGridFormatsEverythingElseNormally()
    {
        Assert.Equal("$1,500.00", CellFormat.Grid(1500m, ColumnFormat.Money));
        Assert.Equal("0", CellFormat.Grid("0", ColumnFormat.Text));
        Assert.Equal("", CellFormat.Grid(null, ColumnFormat.Money));
    }

    [Theory]
    [InlineData(0, false, "0")]
    [InlineData(950, false, "950")]
    [InlineData(12_900, false, "12.9K")]
    [InlineData(4_000_000, true, "$4M")]
    [InlineData(12_480_350.25, true, "$12.5M")]
    [InlineData(-2_500, true, "-$2.5K")]
    public void CompactsNumbersForChartAxes(double value, bool money, string expected) =>
        Assert.Equal(expected, CellFormat.Compact((decimal)value, money));

    [Theory]
    [InlineData(1, "Ene 2026")]
    [InlineData(8, "Ago 2026")]
    [InlineData(12, "Dic 2026")]
    public void LabelsMonthsWithSpanishAbbreviations(int month, string expected) =>
        Assert.Equal(expected, CellFormat.MonthLabel(new DateOnly(2026, month, 1)));
}
