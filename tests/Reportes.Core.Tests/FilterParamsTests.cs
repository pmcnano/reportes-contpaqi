using Reportes.Core;

namespace Reportes.Core.Tests;

public class FilterParamsTests
{
    static readonly DateOnly Today = new(2026, 12, 5);

    [Fact]
    public void DefaultsToTheStartOfTheYearThroughToday()
    {
        var filters = FilterParams.Default(Today);

        Assert.Equal(new DateOnly(2026, 1, 1), filters.StartDate);
        Assert.Equal(Today, filters.EndDate);
    }

    [Fact]
    public void TrimsTextFiltersAndTreatsBlankOnesAsUnset()
    {
        var filters = FilterParams.Default(Today) with
        {
            Product = "  AGUA ", ProductCode = "", Customer = "   ", CustomerCode = null,
            SupplierCode = " P12 ",
        };

        Assert.Equal("AGUA", filters.Product);
        Assert.Null(filters.ProductCode);
        Assert.Null(filters.Customer);
        Assert.Null(filters.CustomerCode);
        Assert.Equal("P12", filters.SupplierCode);
    }

    [Fact]
    public void RejectsAnEndDateBeforeTheStartDate()
    {
        var filters = FilterParams.Default(Today) with { EndDate = new DateOnly(2025, 12, 31) };

        Assert.Equal(
            "«Hasta» es anterior a «Desde»: revisa el rango de fechas.", filters.Error);
    }

    [Fact]
    public void AcceptsASingleDayRange()
    {
        var filters = FilterParams.Default(Today) with { StartDate = Today, EndDate = Today };

        Assert.Null(filters.Error);
    }

    [Fact]
    public void SlugIsTheDateRange()
    {
        var filters = FilterParams.Default(Today) with { StartDate = new DateOnly(2026, 2, 3) };

        Assert.Equal("20260203-20261205", filters.Slug);
    }

    [Fact]
    public void SlugIsTheYearWhenOneIsSet()
    {
        var filters = FilterParams.Default(Today) with { Year = 2025 };

        Assert.Equal("2025", filters.Slug);
    }
}
