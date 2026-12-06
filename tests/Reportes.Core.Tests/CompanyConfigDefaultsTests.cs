using Reportes.Core;

namespace Reportes.Core.Tests;

// Rows shaped like a real CONTPAQi company's catalog.
public class CompanyConfigDefaultsTests
{
    const int Abono = 1, Cargo = 0, NoNature = 2;

    static readonly ConceptStats[] Concepts =
    [
        new(10, "FACTURA NORTE", DocumentType: 4, Nature: Cargo, Documents: 2405, WithAmount: 2405),
        new(11, "FACTURA CREDITO SUR", 4, Cargo, Documents: 1720, WithAmount: 1720),
        new(12, "Carta Porte Traslado NORTE", 4, Cargo, Documents: 120, WithAmount: 0),
        new(14, "Carta Porte Traslado SUR", 4, Cargo, Documents: 300, WithAmount: 1)
        {
            IsWaybill = true,
        },
        new(13, "Factura al Contado", 4, Cargo, Documents: 0, WithAmount: 0),
        new(20, "DEVOLUCION NORTE", 5, Abono, Documents: 40, WithAmount: 40),
        new(21, "Devolución sobre Venta", 5, Abono, Documents: 0, WithAmount: 0),
        new(30, "NOTA DE CREDITO NORTE", 7, Abono, Documents: 1180, WithAmount: 1180),
        new(40, "Compra", 19, NoNature, Documents: 2210, WithAmount: 2210),
        new(41, "Devolución sobre Compra", 20, Cargo, Documents: 9, WithAmount: 9),
    ];

    static readonly WarehouseStats[] Warehouses =
    [
        new(1, "NORTE", RecentSalesLines: 1500),
        new(3, "SUR", RecentSalesLines: 1800),
        new(6, "MERMAS", RecentSalesLines: 0),
    ];

    static CompanyConfig Defaults() => CompanyConfigDefaults.Detect(Concepts, Warehouses);

    [Fact]
    public void SalesAreInvoiceConceptsWithAmounts() =>
        Assert.Equal([10, 11], Defaults().SalesConcepts);

    [Fact]
    public void TheDetailReportAddsReturnsThatWereUsed() =>
        Assert.Equal([10, 11, 20], Defaults().DetailConcepts);

    [Fact]
    public void ReturnsAreNegativeBecauseTheirTypeIsAnAbono() =>
        Assert.Equal([20], Defaults().NegativeConcepts);

    [Fact]
    public void CreditNotesAreLeftOut() =>
        Assert.DoesNotContain(30, Defaults().DetailConcepts);

    [Fact]
    public void PurchasesAreCompraConceptsThatWereUsed() =>
        Assert.Equal([40], Defaults().PurchaseConcepts);

    [Fact]
    public void BranchesAreWarehousesThatSoldInTheLastYear() =>
        Assert.Equal([new Branch(1, "NORTE"), new Branch(3, "SUR")], Defaults().Branches);
}

public class CompanyConfigMatchingTests
{
    static readonly CompanyConfig Config =
        new([1, 2], [1, 2, 5], [5], [9], [new Branch(1, "NORTE"), new Branch(3, "SUR")]);

    [Fact]
    public void MatchesTheSameChoicesInAnyOrder() =>
        Assert.True(Config.Matches(
            new([2, 1], [5, 2, 1], [5], [9], [new Branch(3, "SUR"), new Branch(1, "NORTE")])));

    [Fact]
    public void DoesNotMatchDifferentChoices()
    {
        Assert.False(Config.Matches(Config with { NegativeConcepts = [] }));
        Assert.False(Config.Matches(Config with { Branches = [new Branch(1, "NORTE")] }));
    }
}
