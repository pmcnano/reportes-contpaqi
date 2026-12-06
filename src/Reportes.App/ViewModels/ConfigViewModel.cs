using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Reportes.Core;
using Reportes.Data;

namespace Reportes.App.ViewModels;

public sealed partial class ConceptChoice(ConceptStats concept) : ObservableObject
{
    public int Id => concept.Id;
    public string Name => concept.Name;
    public string TypeName => concept.TypeName;
    public int Documents => concept.Documents;

    [ObservableProperty] public partial bool InSales { get; set; }
    [ObservableProperty] public partial bool InDetail { get; set; }
    [ObservableProperty] public partial bool IsNegative { get; set; }
    [ObservableProperty] public partial bool InPurchases { get; set; }
}

public sealed partial class WarehouseChoice(WarehouseStats warehouse) : ObservableObject
{
    public int Id => warehouse.Id;
    public string Name => warehouse.Name;
    public int RecentSalesLines => warehouse.RecentSalesLines;

    [ObservableProperty] public partial bool IsBranch { get; set; }
}

/// <summary>Which concepts each report counts and which warehouses are branches.</summary>
public partial class ConfigViewModel(ICompanyData data, CompanyConfig current) : ViewModelBase
{
    static readonly int[] SalesSideTypes =
        [DocumentTypes.Invoice, DocumentTypes.SalesReturn, DocumentTypes.CreditNote];
    static readonly int[] PurchaseSideTypes =
        [DocumentTypes.Purchase, DocumentTypes.PurchaseReturn];

    CompanyConfig? detected;

    public event Action<CompanyConfig?>? Closed;

    [ObservableProperty]
    public partial IReadOnlyList<ConceptChoice> SalesConcepts { get; set; } = [];
    [ObservableProperty]
    public partial IReadOnlyList<ConceptChoice> PurchaseConcepts { get; set; } = [];
    [ObservableProperty]
    public partial IReadOnlyList<WarehouseChoice> Warehouses { get; set; } = [];
    [ObservableProperty] public partial bool IsLoading { get; set; }
    [ObservableProperty] public partial string? Error { get; set; }

    public async Task LoadAsync(CancellationToken ct = default)
    {
        IsLoading = true;
        try
        {
            var catalog = await data.LoadCatalogAsync(ct);
            detected = await data.DetectDefaultsAsync(ct);
            SalesConcepts = Choices(catalog, SalesSideTypes);
            PurchaseConcepts = Choices(catalog, PurchaseSideTypes);
            Warehouses = [.. catalog.Warehouses.Select(w => new WarehouseChoice(w))];
            Apply(current);
        }
        catch (Exception e) when (e is ConnectionFailedException or QueryFailedException)
        {
            Error = e.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }

    // Unused concepts would only add noise, unless they're already chosen.
    IReadOnlyList<ConceptChoice> Choices(CompanyCatalogInfo catalog, int[] types) =>
    [
        .. catalog.Concepts
            .Where(c => types.Contains(c.DocumentType) && (c.Documents > 0 || IsChosen(c.Id)))
            .OrderBy(c => c.Id)
            .Select(c => new ConceptChoice(c)),
    ];

    bool IsChosen(int id) =>
        current.SalesConcepts.Contains(id) || current.DetailConcepts.Contains(id)
        || current.PurchaseConcepts.Contains(id);

    void Apply(CompanyConfig config)
    {
        foreach (var c in SalesConcepts.Concat(PurchaseConcepts))
        {
            c.InSales = config.SalesConcepts.Contains(c.Id);
            c.InDetail = config.DetailConcepts.Contains(c.Id);
            c.IsNegative = config.NegativeConcepts.Contains(c.Id);
            c.InPurchases = config.PurchaseConcepts.Contains(c.Id);
        }
        foreach (var w in Warehouses)
            w.IsBranch = config.Branches.Any(b => b.WarehouseId == w.Id);
    }

    [RelayCommand]
    async Task UseDetected(CancellationToken ct)
    {
        detected = await data.DetectDefaultsAsync(ct);
        Apply(detected);
    }

    [RelayCommand]
    void Save()
    {
        var config = Chosen();
        Error = config.SalesConcepts.Count == 0
            ? "Elige al menos un concepto para «Ventas»."
            : config.DetailConcepts.Count == 0
                ? "Elige al menos un concepto para «Reporte de Ventas»."
                : null;
        if (Error is not null) return;

        // Matching the detected values: keep detecting, so new concepts show up on their own.
        if (detected is not null && config.Matches(detected))
            data.ResetConfig();
        else
            data.SaveConfig(config);
        Closed?.Invoke(config);
    }

    [RelayCommand]
    void Cancel() => Closed?.Invoke(null);

    CompanyConfig Chosen() => new(
        SalesConcepts: [.. SalesConcepts.Where(c => c.InSales).Select(c => c.Id)],
        DetailConcepts: [.. SalesConcepts.Where(c => c.InDetail).Select(c => c.Id)],
        NegativeConcepts: [.. SalesConcepts.Where(c => c.IsNegative).Select(c => c.Id)],
        PurchaseConcepts: [.. PurchaseConcepts.Where(c => c.InPurchases).Select(c => c.Id)],
        Branches: [.. Warehouses.Where(w => w.IsBranch).Select(w => new Branch(w.Id, w.Name))]);
}
