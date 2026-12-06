namespace Reportes.Core;

/// <summary>A figure for the period and the same period a year earlier.</summary>
public sealed record Kpi(decimal Current, decimal Previous)
{
    public decimal? ChangePercent => Previous > 0
        ? Math.Round((Current - Previous) / Previous * 100, 1, MidpointRounding.AwayFromZero)
        : null;
}

/// <summary>Sales per month; the current year has no values after the month in progress.</summary>
public sealed record MonthlySales(
    int Year, int PreviousYear, IReadOnlyList<decimal?> Current, IReadOnlyList<decimal> Previous,
    int? MonthInProgress);

public sealed record RankedItem(string Label, decimal Value);

public sealed record Dashboard(
    int Year, string PeriodLabel, Kpi Sales, Kpi Units, Kpi Customers, MonthlySales Monthly,
    IReadOnlyList<RankedItem> TopProductsBySales, IReadOnlyList<RankedItem> TopCustomers,
    IReadOnlyList<RankedItem> TopProductsByUnits);

/// <summary>
/// The dashboard's figures. Invoice totals are summed once per invoice, never once per line,
/// and cancelled invoices are left out, so they agree with the reports.
/// </summary>
public static class DashboardData
{
    static readonly string[] MonthNames =
        ["Ene", "Feb", "Mar", "Abr", "May", "Jun", "Jul", "Ago", "Sep", "Oct", "Nov", "Dic"];

    // CTIPOCLIENTE 1 = cliente, 3 = cliente y proveedor.
    const string SalesDocuments = """
        FROM dbo.admDocumentos d
        INNER JOIN dbo.admClientes c ON d.CIDCLIENTEPROVEEDOR = c.CIDCLIENTEPROVEEDOR
        WHERE d.CIDCONCEPTODOCUMENTO IN (@conceptos)
          AND d.CCANCELADO = 0
          AND c.CTIPOCLIENTE IN (1, 3)
        """;

    const string KpiSql = $"""
        WITH docs AS (
          SELECT d.CIDDOCUMENTO, d.CNETO, d.CIDCLIENTEPROVEEDOR
          {SalesDocuments}
            AND d.CFECHA >= @desde AND d.CFECHA < DATEADD(day, 1, @hasta)
        )
        SELECT
          (SELECT SUM(CNETO) FROM docs) AS IMPORTE,
          (SELECT SUM(m.CUNIDADES) FROM docs
           INNER JOIN dbo.admMovimientos m ON m.CIDDOCUMENTO = docs.CIDDOCUMENTO) AS UNIDADES,
          (SELECT COUNT(DISTINCT CIDCLIENTEPROVEEDOR) FROM docs) AS CLIENTES
        """;

    const string MonthlySql = $"""
        SELECT YEAR(d.CFECHA) AS ANIO, MONTH(d.CFECHA) AS MES, SUM(d.CNETO) AS IMPORTE
        {SalesDocuments}
          AND YEAR(d.CFECHA) IN (@anio, @anio_anterior)
        GROUP BY YEAR(d.CFECHA), MONTH(d.CFECHA)
        """;

    const string TopCustomersSql = $"""
        SELECT TOP 10 c.CRAZONSOCIAL AS NOMBRE, c.CCODIGOCLIENTE AS CODIGO, SUM(d.CNETO) AS VALOR
        {SalesDocuments}
          AND YEAR(d.CFECHA) = @anio
        GROUP BY c.CIDCLIENTEPROVEEDOR, c.CRAZONSOCIAL, c.CCODIGOCLIENTE
        ORDER BY SUM(d.CNETO) DESC
        """;

    static string TopProductsSql(string measure) => $"""
        SELECT TOP 10 p.CNOMBREPRODUCTO AS NOMBRE, p.CCODIGOPRODUCTO AS CODIGO,
          SUM(m.{measure}) AS VALOR
        FROM dbo.admMovimientos m
        INNER JOIN dbo.admDocumentos d ON m.CIDDOCUMENTO = d.CIDDOCUMENTO
        INNER JOIN dbo.admProductos p ON m.CIDPRODUCTO = p.CIDPRODUCTO
        INNER JOIN dbo.admClientes c ON d.CIDCLIENTEPROVEEDOR = c.CIDCLIENTEPROVEEDOR
        WHERE d.CIDCONCEPTODOCUMENTO IN (@conceptos)
          AND d.CCANCELADO = 0
          AND c.CTIPOCLIENTE IN (1, 3)
          AND YEAR(d.CFECHA) = @anio
        GROUP BY p.CIDPRODUCTO, p.CNOMBREPRODUCTO, p.CCODIGOPRODUCTO
        ORDER BY SUM(m.{measure}) DESC
        """;

    public static async Task<Dashboard> LoadAsync(
        IQueryRunner db, CompanyConfig config, int year, DateOnly today, CancellationToken ct)
    {
        var isCurrent = year == today.Year;
        var end = isCurrent ? today : new DateOnly(year, 12, 31);
        var start = new DateOnly(year, 1, 1);

        var current = await KpisAsync(db, config, start, end, ct);
        var previous = await KpisAsync(db, config, start.AddYears(-1), end.AddYears(-1), ct);
        var monthly = await MonthlyAsync(db, config, year, isCurrent ? today.Month : null, ct);
        var yearOnly = Parameters(config, ("anio", year));

        return new Dashboard(
            year,
            PeriodLabel(end.Month),
            new Kpi(current.Sales, previous.Sales),
            new Kpi(current.Units, previous.Units),
            new Kpi(current.Customers, previous.Customers),
            monthly,
            TopCustomers: await RankedAsync(db, TopCustomersSql, yearOnly, ct),
            TopProductsByUnits: await RankedAsync(db, TopProductsSql("CUNIDADES"), yearOnly, ct),
            TopProductsBySales: await RankedAsync(db, TopProductsSql("CNETO"), yearOnly, ct));
    }

    static async Task<(decimal Sales, decimal Units, decimal Customers)> KpisAsync(
        IQueryRunner db, CompanyConfig config, DateOnly start, DateOnly end, CancellationToken ct)
    {
        var parameters = Parameters(
            config, ("desde", start.ToDateTime(TimeOnly.MinValue)),
            ("hasta", end.ToDateTime(TimeOnly.MinValue)));
        var row = (await db.QueryAsync(KpiSql, parameters, ct)).FirstOrDefault();
        return (Number(row?["IMPORTE"]), Number(row?["UNIDADES"]), Number(row?["CLIENTES"]));
    }

    static async Task<MonthlySales> MonthlyAsync(
        IQueryRunner db, CompanyConfig config, int year, int? monthInProgress,
        CancellationToken ct)
    {
        var rows = await db.QueryAsync(
            MonthlySql, Parameters(config, ("anio", year), ("anio_anterior", year - 1)), ct);
        decimal Sales(int y, int month) => rows
            .Where(r => Number(r["ANIO"]) == y && Number(r["MES"]) == month)
            .Sum(r => Number(r["IMPORTE"]));

        var months = Enumerable.Range(1, 12).ToList();
        return new MonthlySales(
            year, year - 1,
            [.. months.Select(m => m > (monthInProgress ?? 12) ? null : (decimal?)Sales(year, m))],
            [.. months.Select(m => Sales(year - 1, m))],
            monthInProgress);
    }

    // Names that repeat in the list get their code, so both bars stay apart.
    static async Task<IReadOnlyList<RankedItem>> RankedAsync(
        IQueryRunner db, string sql, Dictionary<string, object?> parameters, CancellationToken ct)
    {
        var rows = await db.QueryAsync(sql, parameters, ct);
        var names = rows.Select(r => r["NOMBRE"] as string ?? "").ToList();
        return rows.Select((r, i) => new RankedItem(
            names.Count(n => n == names[i]) > 1 ? $"{names[i]} ({r["CODIGO"]})" : names[i],
            Number(r["VALOR"]))).ToList();
    }

    static Dictionary<string, object?> Parameters(
        CompanyConfig config, params (string Name, object Value)[] values)
    {
        var parameters = new Dictionary<string, object?> { ["conceptos"] = config.SalesConcepts };
        foreach (var (name, value) in values) parameters[name] = value;
        return parameters;
    }

    static string PeriodLabel(int lastMonth) =>
        lastMonth == 1 ? MonthNames[0] : $"{MonthNames[0]}–{MonthNames[lastMonth - 1]}";

    static decimal Number(object? value) => value as decimal? ?? 0m;
}
