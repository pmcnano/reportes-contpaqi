namespace Reportes.Core;

/// <summary>A branch is a warehouse (admAlmacenes) the company reports by.</summary>
public sealed record Branch(int WarehouseId, string Name);

/// <summary>
/// Which concepts each report counts and which warehouses are branches, per company. Concepts
/// are CIDCONCEPTODOCUMENTO values of the company database.
/// </summary>
public sealed record CompanyConfig(
    IReadOnlyList<int> SalesConcepts,
    IReadOnlyList<int> DetailConcepts,
    IReadOnlyList<int> NegativeConcepts,
    IReadOnlyList<int> PurchaseConcepts,
    IReadOnlyList<Branch> Branches)
{
    /// <summary>Same choices, in any order.</summary>
    public bool Matches(CompanyConfig other) =>
        Same(SalesConcepts, other.SalesConcepts)
        && Same(DetailConcepts, other.DetailConcepts)
        && Same(NegativeConcepts, other.NegativeConcepts)
        && Same(PurchaseConcepts, other.PurchaseConcepts)
        && Same(Branches.Select(b => b.WarehouseId), other.Branches.Select(b => b.WarehouseId));

    static bool Same(IEnumerable<int> a, IEnumerable<int> b) => a.ToHashSet().SetEquals(b);
}

/// <summary>
/// A concept with its document type (admDocumentosModelo), that type's nature (1 = abono) and
/// how many non-cancelled documents use it, in total and with a non-zero amount.
/// </summary>
public sealed record ConceptStats(
    int Id, string Name, int DocumentType, int Nature, int Documents, int WithAmount)
{
    /// <summary>Carta Porte (admConceptos.CCARTAPOR): waybills filed as invoices.</summary>
    public bool IsWaybill { get; init; }

    /// <summary>The document type's name in CONTPAQi, such as "Factura".</summary>
    public string TypeName { get; init; } = "";
}

/// <summary>A warehouse and how many invoice lines it had in the last year.</summary>
public sealed record WarehouseStats(int Id, string Name, int RecentSalesLines);

public static class DocumentTypes
{
    public const int Invoice = 4, SalesReturn = 5, CreditNote = 7;
    public const int Purchase = 19, PurchaseReturn = 20;
    public const int AbonoNature = 1;
}

public static class CompanyConfigDefaults
{
    /// <summary>
    /// Used invoice concepts except Carta Porte waybills; the detail report adds used returns,
    /// shown negative. Credit notes are left out.
    /// </summary>
    public static CompanyConfig Detect(
        IEnumerable<ConceptStats> concepts, IEnumerable<WarehouseStats> warehouses)
    {
        var all = concepts.OrderBy(c => c.Id).ToList();
        var sales = all.Where(c =>
            c.DocumentType == DocumentTypes.Invoice && c.WithAmount > 0 && !c.IsWaybill);
        var returns =
            all.Where(c => c.DocumentType == DocumentTypes.SalesReturn && c.Documents > 0);
        var detail = sales.Concat(returns).OrderBy(c => c.Id).ToList();

        return new CompanyConfig(
            SalesConcepts: [.. sales.Select(c => c.Id)],
            DetailConcepts: [.. detail.Select(c => c.Id)],
            NegativeConcepts:
                [.. detail.Where(c => c.Nature == DocumentTypes.AbonoNature).Select(c => c.Id)],
            PurchaseConcepts:
                [.. all.Where(c => c.DocumentType == DocumentTypes.Purchase && c.Documents > 0)
                    .Select(c => c.Id)],
            Branches:
                [.. warehouses.Where(w => w.RecentSalesLines > 0).OrderBy(w => w.Id)
                    .Select(w => new Branch(w.Id, w.Name))]);
    }
}
