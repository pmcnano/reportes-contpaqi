using Reportes.Core;

namespace Reportes.Core.Tests;

public class PartyDirectoryTests
{
    [Theory]
    [InlineData("")]
    [InlineData(" P ")]
    public async Task NeedsAtLeastTwoCharacters(string term)
    {
        var db = new FakeQueryRunner();

        var found = await PartyDirectory.SearchAsync(db, term, suppliers: false, default);

        Assert.Empty(found);
        Assert.Null(db.Sql);
    }

    [Fact]
    public async Task MatchesTheNameAnywhereOrTheCodeFromTheStart()
    {
        var db = new FakeQueryRunner(new Dictionary<string, object?>
        {
            ["CCODIGOCLIENTE"] = "C026", ["CRAZONSOCIAL"] = "COMERCIAL SA",
        });

        var found = await PartyDirectory.SearchAsync(db, " comercial ", suppliers: false, default);

        Assert.Equal([new Party("C026", "COMERCIAL SA")], found);
        Assert.Contains("CRAZONSOCIAL LIKE CONCAT('%', @q, '%')", db.Sql);
        Assert.Contains("CCODIGOCLIENTE LIKE CONCAT(@q, '%')", db.Sql);
        Assert.Contains("TOP 20", db.Sql);
        Assert.Equal("comercial", db.Parameters!["q"]);
        Assert.DoesNotContain("CTIPOCLIENTE", db.Sql);
    }

    [Fact]
    public async Task SupplierSearchOnlyListsSuppliers()
    {
        var db = new FakeQueryRunner();

        await PartyDirectory.SearchAsync(db, "omega", suppliers: true, default);

        Assert.Contains("CTIPOCLIENTE IN (2, 3)", db.Sql);
    }

    [Fact]
    public void DisplaysTheCodeWithTheName() =>
        Assert.Equal("COMERCIAL SA (C026)", new Party("C026", "COMERCIAL SA").ToString());
}
