using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Reportes.App.ViewModels;
using Reportes.App.Views;
using Reportes.Core;

namespace Reportes.App.Tests;

public class ReportsViewRenderingTests
{
    [AvaloniaFact]
    public async Task ShowsTheReportResultInTheGrid()
    {
        var data = new FakeCompanyData();
        (string Code, string Name, decimal Price)[] products =
        [
            ("PR103", "FILTRO 200 PZAS", 670m), ("PR063", "SUERO ORAL 1L", 45.5m),
            ("PR210", "GUANTES DE NITRILO", 189m), ("PR077", "JERINGA 10 ML", 3.2m),
        ];
        (string Code, string Name)[] customers =
        [
            ("C019", "ABARROTES LA ESPERANZA"), ("C026", "COMERCIAL DEL NORTE"),
            ("C031", "GRANJAS DEL SURESTE"),
        ];
        data.Runner.Rows =
        [
            .. Enumerable.Range(0, 8).Select(i =>
            {
                var (product, customer) = (products[i % 4], customers[i % 3]);
                var units = 5m * (i % 3 + 1) * (product.Price < 10 ? 100 : 1);
                return new Dictionary<string, object?>(Sample.SaleRow(units * product.Price))
                {
                    ["CCODIGOPRODUCTO"] = product.Code, ["CNOMBREPRODUCTO"] = product.Name,
                    ["CCODIGOCLIENTE"] = customer.Code, ["CRAZONSOCIAL"] = customer.Name,
                    ["CFECHA"] = new DateTime(2026, 11, 28 - i), ["FOLIO_SERIE"] = $"{2140 - i} A",
                    ["CPRECIO"] = product.Price, ["CUNIDADES"] = units,
                };
            }),
        ];
        var screen = new ReportsViewModel(
            Sample.Session, data, new FakeFileSaver(), () => new DateOnly(2026, 12, 5));
        await screen.LoadAsync();
        screen.SelectedReport = screen.Reports[0];
        await screen.CurrentReport!.RunCommand.ExecuteAsync(null);

        var window = new Window
        {
            Width = 1280, Height = 800, Content = new ReportsView { DataContext = screen },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var grid = window.GetVisualDescendants().OfType<DataGrid>().Single();
        grid.ScrollIntoView(grid.ItemsSource!.Cast<object>().First(), grid.Columns[^1]);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(15, grid.Columns.Count);
        Assert.All(grid.Columns, c => Assert.NotNull(c.ClipboardContentBinding));
        screen.CurrentReport.SortCommand.Execute(14);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Importe ↑", ((TextBlock)grid.Columns[14].Header!).Text);
        Assert.Equal(9, screen.CurrentReport.GridRows.Count);
        SaveFrame(window, "reports-view.png");
    }

    [AvaloniaFact]
    public async Task PresetButtonsSetTheDates()
    {
        var screen = new ReportsViewModel(
            Sample.Session, new FakeCompanyData(), new FakeFileSaver(),
            () => new DateOnly(2026, 12, 5));
        await screen.LoadAsync();
        screen.SelectedReport = screen.Reports[0];
        var window = new Window { Content = new ReportsView { DataContext = screen } };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var button = window.GetVisualDescendants().OfType<Button>()
            .Single(b => b.Content as string == "Año anterior");
        button.Command!.Execute(button.CommandParameter);

        Assert.Equal(new DateTime(2025, 1, 1), screen.CurrentReport!.StartDate);
        Assert.Equal(new DateTime(2025, 12, 31), screen.CurrentReport.EndDate);
    }

    [AvaloniaFact]
    public async Task APerCustomerReportShowsTheCustomerPickerAndTheHint()
    {
        var screen = new ReportsViewModel(
            Sample.Session, new FakeCompanyData(), new FakeFileSaver(),
            () => new DateOnly(2026, 12, 5));
        await screen.LoadAsync();
        screen.SelectedReport =
            screen.Reports.Single(r => r.Id == "unidades_por_cliente_por_mes");
        await screen.CurrentReport!.RunCommand.ExecuteAsync(null);
        var window = new Window
        {
            Width = 1280, Height = 800, Content = new ReportsView { DataContext = screen },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var picker = window.GetVisualDescendants().OfType<AutoCompleteBox>().Single();
        Assert.True(picker.IsEffectivelyVisible);
        Assert.NotNull(picker.AsyncPopulator);
        Assert.Contains(
            window.GetVisualDescendants().OfType<TextBlock>(),
            t => t.Text == "Busca y elige un cliente para ver este reporte."
                && t.IsEffectivelyVisible);
        SaveFrame(window, "per-customer.png");
    }

    [AvaloniaFact]
    public async Task ShowsAnEmptyStateWhenNothingMatches()
    {
        var screen = new ReportsViewModel(
            Sample.Session, new FakeCompanyData(), new FakeFileSaver(),
            () => new DateOnly(2026, 12, 5));
        await screen.LoadAsync();
        screen.SelectedReport = screen.Reports[0];
        await screen.CurrentReport!.RunCommand.ExecuteAsync(null);
        var window = new Window
        {
            Width = 1280, Height = 800, Content = new ReportsView { DataContext = screen },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Contains(
            window.GetVisualDescendants().OfType<TextBlock>(),
            t => t.Text == "Sin resultados" && t.IsEffectivelyVisible);
        SaveFrame(window, "empty.png");
    }

    [AvaloniaFact]
    public async Task ConnectionScreenListsCompaniesAfterTesting()
    {
        var server = new FakeServer { Companies = [Sample.GP, Sample.Prueba] };
        using var settings = new TempSettings();
        var screen = new ConnectionViewModel(server, settings.Store, Sample.Session);
        await screen.TestConnectionCommand.ExecuteAsync(null);
        var window = new Window
        {
            Width = 1280, Height = 800, Content = new ConnectionView { DataContext = screen },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.True(window.GetVisualDescendants().OfType<ComboBox>().Single().IsEffectivelyVisible);
        SaveFrame(window, "connection.png");
    }

    [AvaloniaFact]
    public async Task ConfigurationScreenShowsConceptsAndBranches()
    {
        var data = new FakeCompanyData
        {
            Catalog = new(
                [
                    new ConceptStats(10, "FACTURA NORTE", 4, 0, 2405, 2403)
                    {
                        TypeName = "Factura",
                    },
                    new ConceptStats(11, "FACTURA SUR", 4, 0, 1890, 1890)
                    {
                        TypeName = "Factura",
                    },
                    new ConceptStats(20, "DEVOLUCION NORTE", 5, 1, 40, 40)
                    {
                        TypeName = "Devolución sobre Venta",
                    },
                    new ConceptStats(30, "NOTA DE CREDITO NORTE", 7, 1, 1180, 1180)
                    {
                        TypeName = "Nota de Crédito",
                    },
                    new ConceptStats(40, "Compra", 19, 2, 2210, 2210) { TypeName = "Compra" },
                ],
                [new WarehouseStats(1, "NORTE", 1500), new WarehouseStats(3, "SUR", 1800),
                 new WarehouseStats(6, "MERMAS", 0)]),
        };
        var screen = new ReportsViewModel(
            Sample.Session, data, new FakeFileSaver(), () => new DateOnly(2026, 12, 5));
        await screen.LoadAsync();
        screen.OpenConfigCommand.Execute(null);
        await screen.ConfigPage!.LoadAsync();
        var window = new Window
        {
            Width = 1280, Height = 860, Content = new ReportsView { DataContext = screen },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        // Sample config: 1 sales, 2 detail, 1 negative, 1 purchase concept and 2 branches.
        var checkBoxes = window.GetVisualDescendants().OfType<ConfigView>().Single()
            .GetVisualDescendants().OfType<CheckBox>();
        Assert.Equal(7, checkBoxes.Count(c => c.IsChecked == true));
        SaveFrame(window, "config.png");
    }

    [AvaloniaFact]
    public async Task StockReportHasAColumnPerBranch()
    {
        var data = new FakeCompanyData();
        data.Runner.Rows =
        [
            .. new[] { ("PR063", "SUERO ORAL 1L", 966m), ("PR103", "FILTROS /200 PZAS", 12m) }
                .SelectMany(p => new[] { (p, 1), (p, 3) })
                .Select(x => new Dictionary<string, object?>
                {
                    ["CODIGO"] = x.p.Item1, ["PRODUCTO"] = x.p.Item2,
                    ["CIDALMACEN"] = (decimal)x.Item2, ["EXISTENCIA"] = x.p.Item3 / x.Item2,
                    ["ENT_UNID"] = 100m, ["ENT_COSTO"] = 4520m,
                }),
        ];
        var screen = new ReportsViewModel(
            Sample.Session, data, new FakeFileSaver(), () => new DateOnly(2026, 12, 5));
        await screen.LoadAsync();
        screen.SelectedReport = screen.Reports.Single(r => r.Id == "existencias_por_sucursal");
        await screen.CurrentReport!.RunCommand.ExecuteAsync(null);
        var window = new Window
        {
            Width = 1280, Height = 800, Content = new ReportsView { DataContext = screen },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var grid = window.GetVisualDescendants().OfType<DataGrid>().Single();
        Assert.Equal(7, grid.Columns.Count);
        SaveFrame(window, "stock.png");
    }

    [AvaloniaFact]
    public async Task DashboardShowsFiguresAndCharts()
    {
        decimal[] current =
        [
            950000m, 1020000m, 1180000m, 1050000m, 990000m, 1100000m, 1010000m, 1075000m,
            1040000m, 1120000m, 1210000m, 280000m,
        ];
        decimal[] previous =
        [
            900000m, 860000m, 1010000m, 870000m, 960000m, 905000m, 990000m, 930000m,
            1050000m, 1080000m, 980000m, 1000000m,
        ];
        static Dictionary<string, object?> Kpi(decimal sales, decimal units, decimal customers) =>
            new() { ["IMPORTE"] = sales, ["UNIDADES"] = units, ["CLIENTES"] = customers };
        static IReadOnlyDictionary<string, object?>[] Top(
            params (string Name, decimal Value)[] rows) =>
        [
            .. rows.Select(r => new Dictionary<string, object?>
            {
                ["NOMBRE"] = r.Name, ["CODIGO"] = "X", ["VALOR"] = r.Value,
            }),
        ];
        var data = new FakeCompanyData();
        var script = data.Runner.Script;
        script.Enqueue([Kpi(12_480_350.25m, 1_950_000m, 60m)]);
        script.Enqueue([Kpi(11_025_000m, 2_000_000m, 57m)]);
        script.Enqueue(
        [
            .. current.Select((v, i) => new Dictionary<string, object?>
            {
                ["ANIO"] = 2026m, ["MES"] = (decimal)(i + 1), ["IMPORTE"] = v,
            }),
            .. previous.Select((v, i) => new Dictionary<string, object?>
            {
                ["ANIO"] = 2025m, ["MES"] = (decimal)(i + 1), ["IMPORTE"] = v,
            }),
        ]);
        script.Enqueue(Top(
            ("COMERCIAL DEL NORTE", 3_150_400m),
            ("GRUPO AGRICOLA SANTA FE", 2_480_900m),
            ("NUTRICION ANIMAL DEL BAJIO", 1_120_350m), ("ABARROTES LA ESPERANZA", 860_200m),
            ("GRANJAS DEL SURESTE", 540_000m)));
        script.Enqueue(Top(
            ("ADAPTADOR UNIVERSAL", 410_000m), ("TUBO 95 ML", 380_500m),
            ("DOSIFICADOR", 120_000m)));
        script.Enqueue(Top(
            ("VITAMINA 250 ML", 5_400_000m), ("FILTRO 200 PZAS", 3_100_000m),
            ("BOLSA 3 LTS", 2_250_000m)));
        var screen = new ReportsViewModel(
            Sample.Session, data, new FakeFileSaver(), () => new DateOnly(2026, 12, 5),
            new FakeServer { Companies = [Sample.GP, Sample.Prueba] });
        await screen.LoadAsync();
        await screen.Dashboard!.LoadCommand.ExecutionTask!;
        var window = new Window
        {
            Width = 1280, Height = 1100, Content = new ReportsView { DataContext = screen },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(3, window.GetVisualDescendants().OfType<Controls.BarChart>().Count());
        Assert.True(window.GetVisualDescendants().OfType<ComboBox>().Single().IsEffectivelyVisible);
        Assert.Equal("$12,480,350", screen.Dashboard.Tiles[0].Value);
        SaveFrame(window, "dashboard.png");
    }

    static void SaveFrame(Window window, string name)
    {
        if (Environment.GetEnvironmentVariable("REPORTES_SCREENSHOTS") is not { } folder) return;
        window.CaptureRenderedFrame()
            ?.Save(Path.Combine(folder, name), new PngBitmapEncoderOptions());
    }
}
