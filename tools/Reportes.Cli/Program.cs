// Dev helper: runs app code against a real server without the UI, with the company's detected
// configuration. Connection comes from REPORTES_SERVER, REPORTES_USER and REPORTES_PASSWORD.
using Reportes.Core;
using Reportes.Core.Reports;
using Reportes.Data;
using Reportes.Export;

var connection = new ConnectionInfo(
    Env("REPORTES_SERVER"), AuthMode.SqlServer, Env("REPORTES_USER"), Env("REPORTES_PASSWORD"));

try
{
    switch (args)
    {
        case ["empresas"]:
            foreach (var c in await new ContpaqiServer().ListCompaniesAsync(connection, default))
                Console.WriteLine($"{c.Id}\t{c.DisplayName}");
            return 0;

        case ["configuracion", var database]:
            var catalogDb = new SqlQueryRunner(connection, database);
            var concepts = (await CompanyCatalog.ConceptsAsync(catalogDb, default))
                .ToDictionary(c => c.Id, c => c.Name);
            var detected = await CompanyCatalog.DetectDefaultsAsync(catalogDb, default);
            void List(string title, IEnumerable<int> ids) =>
                Console.WriteLine(
                    $"{title}:\n  " + string.Join("\n  ", ids.Select(i => concepts[i])));
            List("Ventas", detected.SalesConcepts);
            List("Reporte de Ventas", detected.DetailConcepts);
            List("Negativos", detected.NegativeConcepts);
            List("Compras", detected.PurchaseConcepts);
            Console.WriteLine("Sucursales:\n  " + string.Join("\n  ", detected.Branches));
            return 0;

        // tablero <base> [--anio N]
        case ["tablero", var database, .. var rest]:
            var dashDb = new SqlQueryRunner(connection, database);
            var dashboard = await DashboardData.LoadAsync(
                dashDb, await CompanyCatalog.DetectDefaultsAsync(dashDb, default),
                Option(rest, "--anio") is { } y ? int.Parse(y) : DateTime.Today.Year,
                DateOnly.FromDateTime(DateTime.Today), default);
            Console.WriteLine($"Periodo {dashboard.PeriodLabel} {dashboard.Year}");
            Console.WriteLine($"Ventas    {dashboard.Sales}");
            Console.WriteLine($"Unidades  {dashboard.Units}");
            Console.WriteLine($"Clientes  {dashboard.Customers}");
            Console.WriteLine("Mensual   " + string.Join(" ", dashboard.Monthly.Current));
            Console.WriteLine("Anterior  " + string.Join(" ", dashboard.Monthly.Previous));
            Console.WriteLine("Top clientes: " + string.Join("; ", dashboard.TopCustomers.Take(3)));
            return 0;

        // buscar <base> <texto> [--proveedores]
        case ["buscar", var database, var term, .. var flags]:
            var parties = await PartyDirectory.SearchAsync(
                new SqlQueryRunner(connection, database), term, flags.Contains("--proveedores"),
                default);
            foreach (var party in parties) Console.WriteLine(party);
            return 0;

        // reporte <id> <base> [--desde F] [--hasta F] [--cliente X] [--producto X]
        //   [--sucursal ID] [--anio N] [--cliente-codigo C] [--proveedor-codigo C] [--codigo C]
        //   [--existencia-al F] [--incluir-cero] [--csv archivo]
        case ["reporte", var id, var database, .. var rest]:
            var report = ReportRegistry.All.Single(r => r.Id == id);
            var db = new SqlQueryRunner(connection, database);
            var config = await CompanyCatalog.DetectDefaultsAsync(db, default);
            var today = DateOnly.FromDateTime(DateTime.Today);
            var filters = FilterParams.Default(today) with
            {
                StartDate = Date(Option(rest, "--desde")) ?? new DateOnly(today.Year, 1, 1),
                EndDate = Date(Option(rest, "--hasta")) ?? today,
                Customer = Option(rest, "--cliente"),
                Product = Option(rest, "--producto"),
                CustomerCode = Option(rest, "--cliente-codigo"),
                SupplierCode = Option(rest, "--proveedor-codigo"),
                BranchId = Option(rest, "--sucursal") is { } branch ? int.Parse(branch) : null,
                Year = Option(rest, "--anio") is { } year ? int.Parse(year) : null,
                ProductCode = Option(rest, "--codigo"),
                AsOfDate = Date(Option(rest, "--existencia-al")),
                IncludeZero = rest.Contains("--incluir-cero"),
            };
            var result = await report.RunAsync(db, config, filters, default);
            Print(result);
            if (Option(rest, "--csv") is { } path)
                File.WriteAllBytes(path, CsvExporter.Export(result));
            return 0;

        default:
            Console.Error.WriteLine(
                "Uso: Reportes.Cli empresas\n" +
                "     Reportes.Cli configuracion <base>\n" +
                "     Reportes.Cli buscar <base> <texto> [--proveedores]\n" +
                "     Reportes.Cli tablero <base> [--anio N]\n" +
                "     Reportes.Cli reporte <id> <base> [filtros] [--csv archivo]");
            return 2;
    }
}
catch (Exception e) when (e is ConnectionFailedException or QueryFailedException)
{
    Console.Error.WriteLine($"{e.Message}\n{e.InnerException?.Message}");
    return 1;
}

static DateOnly? Date(string? value) => value is null ? null : DateOnly.Parse(value);

static string? Option(string[] args, string name) =>
    args.SkipWhile(a => a != name).Skip(1).FirstOrDefault();

static void Print(ReportResult result)
{
    Console.WriteLine($"filas\t{result.Rows.Count}");
    if (result.TotalsRow is not { } totals) return;
    for (var i = 0; i < totals.Length; i++)
        if (totals[i] is not null and not "")
            Console.WriteLine($"{result.Columns[i].Label}\t{totals[i]}");
}

static string Env(string name) =>
    Environment.GetEnvironmentVariable(name)
        ?? throw new InvalidOperationException($"Falta la variable {name}");
