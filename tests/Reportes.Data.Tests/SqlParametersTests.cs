using Reportes.Data;

namespace Reportes.Data.Tests;

public class SqlParametersTests
{
    [Fact]
    public void PassesScalarsThroughAndNullsAsDbNull()
    {
        var (sql, parameters) = SqlParameters.Expand(
            "WHERE a = @desde AND (@cliente IS NULL OR b = @cliente)",
            new Dictionary<string, object?>
            {
                ["desde"] = new DateTime(2026, 1, 1), ["cliente"] = null,
            });

        Assert.Equal("WHERE a = @desde AND (@cliente IS NULL OR b = @cliente)", sql);
        Assert.Equal(
            [("@desde", (object)new DateTime(2026, 1, 1)), ("@cliente", DBNull.Value)],
            parameters);
    }

    [Fact]
    public void ExpandsAListIntoOneParameterPerValue()
    {
        var (sql, parameters) = SqlParameters.Expand(
            "WHERE id IN (@conceptos)",
            new Dictionary<string, object?> { ["conceptos"] = new[] { 7, 9 } });

        Assert.Equal("WHERE id IN (@conceptos0, @conceptos1)", sql);
        Assert.Equal([("@conceptos0", (object)7), ("@conceptos1", (object)9)], parameters);
    }

    [Fact]
    public void AnEmptyListMatchesNothing()
    {
        var (sql, parameters) = SqlParameters.Expand(
            "WHERE id IN (@conceptos)",
            new Dictionary<string, object?> { ["conceptos"] = Array.Empty<int>() });

        Assert.Equal("WHERE id IN (NULL)", sql);
        Assert.Empty(parameters);
    }

    [Fact]
    public void OnlyRewritesTheWholeParameterName()
    {
        var (sql, _) = SqlParameters.Expand(
            "WHERE id IN (@c) AND name = @cliente",
            new Dictionary<string, object?> { ["c"] = new[] { 1 }, ["cliente"] = "ACME" });

        Assert.Equal("WHERE id IN (@c0) AND name = @cliente", sql);
    }

    [Fact]
    public void TextIsAValueNotAList()
    {
        var (_, parameters) = SqlParameters.Expand(
            "WHERE name = @cliente", new Dictionary<string, object?> { ["cliente"] = "ACME" });

        Assert.Equal([("@cliente", (object)"ACME")], parameters);
    }
}

public class SqlValuesTests
{
    // CONTPAQi stores amounts and quantities as float; reports add them up as decimal.
    [Fact]
    public void ReadsEveryNumberAsDecimal()
    {
        Assert.Equal(1234.5m, SqlValues.Normalize(1234.5d));
        Assert.Equal(0.1m, SqlValues.Normalize(0.1f));
        Assert.Equal(30m, SqlValues.Normalize(30));
        Assert.Equal(7m, SqlValues.Normalize(7L));
        Assert.Equal(2m, SqlValues.Normalize((short)2));
        Assert.Equal(1.25m, SqlValues.Normalize(1.25m));
    }

    [Fact]
    public void ReadsDbNullAsNull() => Assert.Null(SqlValues.Normalize(DBNull.Value));

    [Fact]
    public void LeavesTextAndDatesAlone()
    {
        Assert.Equal("ACME", SqlValues.Normalize("ACME"));
        Assert.Equal(new DateTime(2026, 3, 5), SqlValues.Normalize(new DateTime(2026, 3, 5)));
    }
}
