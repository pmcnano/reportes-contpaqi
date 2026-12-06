using Reportes.App.ViewModels;
using Reportes.Core;
using Reportes.Data;

namespace Reportes.App.Tests;

public class ConfigViewModelTests
{
    static ConceptStats Concept(int id, string name, int type, int docs, int nature = 0) =>
        new(id, name, type, nature, docs, docs) { TypeName = $"Tipo {type}" };

    static readonly CompanyCatalogInfo Catalog = new(
        [
            Concept(10, "FACTURA NORTE", 4, 3000),
            Concept(11, "FACTURA SUR", 4, 2900),
            Concept(12, "Factura al Contado", 4, 0),
            Concept(20, "DEVOLUCION NORTE", 5, 40, nature: 1),
            Concept(30, "NOTA DE CREDITO NORTE", 7, 1180, nature: 1),
            Concept(40, "Compra", 19, 2210),
            Concept(50, "Pedido", 2, 25),
        ],
        [new WarehouseStats(1, "NORTE", 1500), new WarehouseStats(6, "DESTRUCCION", 0)]);

    static readonly CompanyConfig Current = new(
        SalesConcepts: [10, 11], DetailConcepts: [10, 11, 20], NegativeConcepts: [20],
        PurchaseConcepts: [40], Branches: [new Branch(1, "NORTE")]);

    readonly FakeCompanyData data = new() { Catalog = Catalog, Detected = Current };

    async Task<ConfigViewModel> Opened()
    {
        var screen = new ConfigViewModel(data, Current);
        await screen.LoadAsync();
        return screen;
    }

    [Fact]
    public async Task ListsUsedSalesSideConceptsWithTheirCurrentChoices()
    {
        var screen = await Opened();

        Assert.Equal(
            ["FACTURA NORTE", "FACTURA SUR", "DEVOLUCION NORTE",
             "NOTA DE CREDITO NORTE"],
            screen.SalesConcepts.Select(c => c.Name));
        var devolucion = screen.SalesConcepts.Single(c => c.Id == 20);
        Assert.False(devolucion.InSales);
        Assert.True(devolucion.InDetail);
        Assert.True(devolucion.IsNegative);
        Assert.Equal("Tipo 5", devolucion.TypeName);
        Assert.Equal(40, devolucion.Documents);
    }

    [Fact]
    public async Task ListsPurchaseConceptsAndWarehousesSeparately()
    {
        var screen = await Opened();

        Assert.Equal(["Compra"], screen.PurchaseConcepts.Select(c => c.Name));
        Assert.True(screen.PurchaseConcepts[0].InPurchases);
        Assert.Equal(["NORTE", "DESTRUCCION"], screen.Warehouses.Select(w => w.Name));
        Assert.True(screen.Warehouses[0].IsBranch);
        Assert.False(screen.Warehouses[1].IsBranch);
    }

    [Fact]
    public async Task SavesTheChosenConfigurationAndCloses()
    {
        var screen = await Opened();
        CompanyConfig? closedWith = null;
        screen.Closed += config => closedWith = config;
        var creditNote = screen.SalesConcepts.Single(c => c.Id == 30);
        (creditNote.InDetail, creditNote.IsNegative) = (true, true);

        screen.SaveCommand.Execute(null);

        Assert.Equal([10, 11, 20, 30], data.Saved!.DetailConcepts);
        Assert.Equal([20, 30], data.Saved.NegativeConcepts);
        Assert.Equal([10, 11], data.Saved.SalesConcepts);
        Assert.Equal([new Branch(1, "NORTE")], data.Saved.Branches);
        Assert.Same(data.Saved, closedWith);
    }

    [Fact]
    public async Task ChoicesEqualToTheDetectedOnesKeepDetecting()
    {
        var screen = await Opened();

        screen.SaveCommand.Execute(null);

        Assert.True(data.WasReset);
        Assert.Null(data.Saved);
    }

    [Fact]
    public async Task UsingTheDetectedValuesRefillsTheChoices()
    {
        data.Detected = Current with { NegativeConcepts = [], DetailConcepts = [10, 11] };
        var screen = await Opened();

        await screen.UseDetectedCommand.ExecuteAsync(null);

        Assert.False(screen.SalesConcepts.Single(c => c.Id == 20).InDetail);
        Assert.Null(data.Saved);
    }

    [Fact]
    public async Task NeedsAtLeastOneSalesConcept()
    {
        var screen = await Opened();
        foreach (var concept in screen.SalesConcepts) concept.InSales = false;

        screen.SaveCommand.Execute(null);

        Assert.Equal("Elige al menos un concepto para «Ventas».", screen.Error);
        Assert.Null(data.Saved);
        Assert.False(data.WasReset);
    }

    [Fact]
    public async Task CancellingClosesWithoutSaving()
    {
        var screen = await Opened();
        var closed = false;
        screen.Closed += config => closed = config is null;

        screen.CancelCommand.Execute(null);

        Assert.True(closed);
        Assert.Null(data.Saved);
    }

    [Fact]
    public async Task ShowsWhyTheCatalogCouldNotBeRead()
    {
        data.FailWith = new QueryFailedException("El reporte falló en la base de datos: x", new());

        var screen = await Opened();

        Assert.Equal("El reporte falló en la base de datos: x", screen.Error);
    }
}
