using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Reportes.Core;
using Reportes.Data;

namespace Reportes.App.ViewModels;

public enum Trend { Flat, Up, Down }

/// <summary>A dashboard figure, its value a year earlier and the change.</summary>
public sealed record KpiTile(
    string Label, string Value, string Comparison, string? Change, Trend Trend);

public sealed record MonthRow(string Month, string Current, string Previous);

/// <summary>The year at a glance: sales, units, customers, monthly sales and top 10s.</summary>
public partial class DashboardViewModel(IQueryRunner db, CompanyConfig config, DateOnly today)
    : ViewModelBase
{
    static readonly string[] MonthNames =
        ["Ene", "Feb", "Mar", "Abr", "May", "Jun", "Jul", "Ago", "Sep", "Oct", "Nov", "Dic"];

    public int MaxYear => today.Year;

    [ObservableProperty] public partial int? Year { get; set; } = today.Year;
    [ObservableProperty] public partial bool IsLoading { get; set; }
    [ObservableProperty] public partial string? Error { get; set; }
    [ObservableProperty] public partial bool ShowTable { get; set; }
    [ObservableProperty] public partial IReadOnlyList<KpiTile> Tiles { get; set; } = [];
    [ObservableProperty] public partial MonthlySales? Monthly { get; set; }
    [ObservableProperty] public partial string? MonthlyTitle { get; set; }
    [ObservableProperty] public partial IReadOnlyList<MonthRow> MonthlyRows { get; set; } = [];
    [ObservableProperty] public partial string? TopsYear { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<RankedItem> TopProductsBySales { get; set; } = [];

    [ObservableProperty] public partial IReadOnlyList<RankedItem> TopCustomers { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<RankedItem> TopProductsByUnits { get; set; } = [];

    [RelayCommand(IncludeCancelCommand = true)]
    async Task Load(CancellationToken ct)
    {
        (Error, IsLoading) = (null, true);
        try
        {
            Show(await DashboardData.LoadAsync(db, config, Year ?? today.Year, today, ct));
        }
        catch (Exception e) when (e is ConnectionFailedException or QueryFailedException)
        {
            Error = e.Message;
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            IsLoading = false;
        }
    }

    void Show(Dashboard d)
    {
        var period = $"{d.PeriodLabel} {d.Year}";
        Tiles =
        [
            Tile($"Ventas {period}", d.Sales, Money, d.Year),
            Tile($"Unidades {period}", d.Units, Whole, d.Year),
            Tile($"Clientes {period}", d.Customers, Whole, d.Year),
        ];
        Monthly = d.Monthly;
        MonthlyTitle = $"Ventas mensuales {d.Year} vs {d.Year - 1}";
        MonthlyRows =
        [
            .. MonthNames.Select((name, i) => new MonthRow(
                name,
                d.Monthly.Current[i] is { } value ? Money(value) : "",
                Money(d.Monthly.Previous[i]))),
        ];
        TopsYear = d.Year.ToString();
        (TopProductsBySales, TopCustomers, TopProductsByUnits) =
            (d.TopProductsBySales, d.TopCustomers, d.TopProductsByUnits);
    }

    static KpiTile Tile(string label, Kpi kpi, Func<decimal, string> format, int year)
    {
        var change = kpi.ChangePercent;
        var trend = change switch { > 0 => Trend.Up, < 0 => Trend.Down, _ => Trend.Flat };
        var text = change switch
        {
            null => null,
            0 => "Sin cambio",
            _ => $"{(change > 0 ? "↑" : "↓")} {Percent(Math.Abs(change.Value))}",
        };
        return new KpiTile(
            label, format(kpi.Current), $"{year - 1}, mismo periodo: {format(kpi.Previous)}",
            text, trend);
    }

    static string Money(decimal value) => "$" + value.ToString("N0", CellFormat.Culture);
    static string Whole(decimal value) => value.ToString("N0", CellFormat.Culture);
    static string Percent(decimal value) => value.ToString("0.#", CellFormat.Culture) + "%";
}

/// <summary>For styling a tile's change by its direction.</summary>
public static class TrendIs
{
    public static readonly Avalonia.Data.Converters.IValueConverter Up =
        new Avalonia.Data.Converters.FuncValueConverter<Trend, bool>(t => t == Trend.Up);
    public static readonly Avalonia.Data.Converters.IValueConverter Down =
        new Avalonia.Data.Converters.FuncValueConverter<Trend, bool>(t => t == Trend.Down);
    public static readonly Avalonia.Data.Converters.IValueConverter Flat =
        new Avalonia.Data.Converters.FuncValueConverter<Trend, bool>(t => t == Trend.Flat);
}
