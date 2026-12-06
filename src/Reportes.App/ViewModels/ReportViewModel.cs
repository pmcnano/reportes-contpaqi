using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Reportes.Core;
using Reportes.Core.Reports;
using Reportes.Data;
using Reportes.Export;

namespace Reportes.App.ViewModels;

public sealed record BranchOption(int? Id, string Name);

/// <summary>A quick date range button; active when it matches the chosen dates.</summary>
public sealed partial class PresetOption(DatePreset preset) : ObservableObject
{
    public DatePreset Preset { get; } = preset;
    public string Label => Preset.Label;
    [ObservableProperty] public partial bool IsActive { get; set; }
}

/// <summary>One grid line, already formatted for display.</summary>
public sealed record GridRow(string[] Cells, bool IsTotal);

/// <summary>One report: its filters, running it, the grid and the exports.</summary>
public partial class ReportViewModel : ViewModelBase
{
    readonly Report report;
    readonly IQueryRunner db;
    readonly IFileSaver saver;
    readonly DateOnly today;
    readonly Action<SavedFilters>? remember;
    string? chosenPreset = "Este año";
    ReportResult? result;
    IReadOnlyList<object?[]> visible = [];
    FilterParams? ranWith;

    public ReportViewModel(
        Report report, IQueryRunner db, CompanyConfig config, IFileSaver saver, DateOnly today,
        SavedFilters? saved = null, Action<SavedFilters>? remember = null)
    {
        (this.report, this.db, this.saver, this.today) = (report, db, saver, today);
        this.remember = remember;
        Config = config;
        var defaults = FilterParams.Default(today);
        (StartDate, EndDate) = (Day(defaults.StartDate), Day(defaults.EndDate));
        PresetOptions = [.. DatePresets.For(today).Select(p => new PresetOption(p))];
        BranchOptions =
        [
            new BranchOption(null, "Todas"),
            .. config.Branches.Select(b => new BranchOption(b.WarehouseId, b.Name)),
        ];
        SelectedBranch = BranchOptions[0];
        Year = today.Year;
        AsOfDate = Day(today);
        HighlightPreset();
        if (saved is not null) Restore(saved);
    }

    void Restore(SavedFilters saved)
    {
        if (PresetOptions.FirstOrDefault(p => p.Label == saved.Preset) is { } preset)
            ApplyPreset(preset);
        else if (saved is { StartDate: { } start, EndDate: { } end })
            (StartDate, EndDate) = (Day(start), Day(end));
        (Customer, Product, ProductCode) =
            (saved.Customer ?? "", saved.Product ?? "", saved.ProductCode ?? "");
        SelectedParty = saved.PartyCode is { } code ? new Party(code, saved.PartyName ?? "") : null;
        SelectedBranch =
            BranchOptions.FirstOrDefault(b => b.Id == saved.BranchId) ?? BranchOptions[0];
        Year = saved.Year ?? today.Year;
        AsOfDate = Day(saved.AsOfDate ?? today);
        IncludeZero = saved.IncludeZero;
    }

    SavedFilters Remembered()
    {
        var preset = PresetOptions.FirstOrDefault(p => p.IsActive && p.Label == chosenPreset)
            ?? PresetOptions.FirstOrDefault(p => p.IsActive);
        return new SavedFilters
        {
            Preset = preset?.Label,
            StartDate = preset is null && StartDate is { } start
                ? DateOnly.FromDateTime(start)
                : null,
            EndDate = preset is null && EndDate is { } end ? DateOnly.FromDateTime(end) : null,
            Customer = Customer, Product = Product, ProductCode = ProductCode,
            PartyCode = SelectedParty?.Code, PartyName = SelectedParty?.Name,
            BranchId = SelectedBranch?.Id, Year = Year,
            AsOfDate = AsOfDate is { } asOf && DateOnly.FromDateTime(asOf) != today
                ? DateOnly.FromDateTime(asOf)
                : null,
            IncludeZero = IncludeZero,
        };
    }

    public CompanyConfig Config { get; }
    public string Title => report.Title;
    public string Description => report.Description;
    public bool ShowDateRange => report.Filters.Contains(ReportFilter.DateRange);
    public bool ShowCustomer => report.Filters.Contains(ReportFilter.CustomerName);
    public bool ShowBranch => report.Filters.Contains(ReportFilter.Branch);
    public bool ShowProduct => report.Filters.Contains(ReportFilter.ProductName);
    public bool ShowYear => report.Filters.Contains(ReportFilter.Year);
    public bool ShowProductCode => report.Filters.Contains(ReportFilter.ProductCode);
    public bool ShowAsOfDate => report.Filters.Contains(ReportFilter.AsOfDate);
    public bool ShowIncludeZero => report.Filters.Contains(ReportFilter.IncludeZero);
    public bool ShowPartySearch => NeedsCustomer || SearchesSuppliers;
    public string PartyLabel => SearchesSuppliers ? "Proveedor" : "Cliente";
    bool NeedsCustomer => report.Filters.Contains(ReportFilter.CustomerSearch);
    bool SearchesSuppliers => report.Filters.Contains(ReportFilter.SupplierSearch);
    public IReadOnlyList<PresetOption> PresetOptions { get; }
    public IReadOnlyList<BranchOption> BranchOptions { get; }

    [ObservableProperty] public partial DateTime? StartDate { get; set; }
    [ObservableProperty] public partial DateTime? EndDate { get; set; }
    [ObservableProperty] public partial string Customer { get; set; } = "";
    [ObservableProperty] public partial BranchOption? SelectedBranch { get; set; }
    [ObservableProperty] public partial string Product { get; set; } = "";
    [ObservableProperty] public partial int? Year { get; set; }
    [ObservableProperty] public partial string ProductCode { get; set; } = "";
    [ObservableProperty] public partial DateTime? AsOfDate { get; set; }
    [ObservableProperty] public partial bool IncludeZero { get; set; }
    [ObservableProperty] public partial Party? SelectedParty { get; set; }
    [ObservableProperty] public partial string? Hint { get; set; }
    [ObservableProperty] public partial bool ShowEmpty { get; set; }

    [ObservableProperty] public partial string? Error { get; set; }
    [ObservableProperty] public partial string? Status { get; set; }
    [ObservableProperty] public partial string? Summary { get; set; }
    [ObservableProperty] public partial string Search { get; set; } = "";
    [ObservableProperty] public partial int? SortColumn { get; set; }
    [ObservableProperty] public partial bool SortDescending { get; set; }
    [ObservableProperty] public partial IReadOnlyList<Column> Columns { get; set; } = [];
    [ObservableProperty] public partial IReadOnlyList<GridRow> GridRows { get; set; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportCsvCommand), nameof(ExportXlsxCommand))]
    public partial bool IsRunning { get; set; }

    [RelayCommand]
    void ApplyPreset(PresetOption option)
    {
        chosenPreset = option.Label;
        (StartDate, EndDate) = (Day(option.Preset.Start), Day(option.Preset.End));
    }

    partial void OnStartDateChanged(DateTime? value) => HighlightPreset();
    partial void OnEndDateChanged(DateTime? value) => HighlightPreset();

    void HighlightPreset()
    {
        // Runs from the constructor before PresetOptions is set.
        foreach (var option in PresetOptions ?? [])
            option.IsActive =
                Day(option.Preset.Start) == StartDate && Day(option.Preset.End) == EndDate;
    }

    [RelayCommand(IncludeCancelCommand = true)]
    async Task Run(CancellationToken ct)
    {
        (Error, Status, Hint, ShowEmpty) = (null, null, null, false);
        if (CurrentFilters() is not { } filters) return;
        remember?.Invoke(Remembered());
        if (NeedsCustomer && filters.CustomerCode is null)
        {
            Hint = "Busca y elige un cliente para ver este reporte.";
            Show(new ReportResult([], []), filters);
            (Summary, ShowEmpty) = (null, false);
            return;
        }

        IsRunning = true;
        try
        {
            Show(await report.RunAsync(db, Config, filters, ct), filters);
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
            IsRunning = false;
        }
    }

    /// <summary>Feeds the customer or supplier picker as the user types.</summary>
    public async Task<IEnumerable<object>> SearchPartiesAsync(string? text, CancellationToken ct)
    {
        try
        {
            return await PartyDirectory.SearchAsync(db, text ?? "", SearchesSuppliers, ct);
        }
        catch (Exception e) when (e is ConnectionFailedException or QueryFailedException)
        {
            Error = e.Message;
            return [];
        }
    }

    bool CanExport() => result is not null && result.Columns.Count > 0 && !IsRunning;

    [RelayCommand(CanExecute = nameof(CanExport))]
    Task ExportCsv(CancellationToken ct) => Save("csv", CsvExporter.Export(Shown()), ct);

    [RelayCommand(CanExecute = nameof(CanExport))]
    Task ExportXlsx(CancellationToken ct) =>
        Save("xlsx", XlsxExporter.Export(Shown(), report.Title), ct);

    // Exports carry what the grid shows: its order, its search, and totals only when complete.
    ReportResult Shown() =>
        new(result!.Columns, visible, Searching ? null : result.TotalsRow);

    bool Searching => !string.IsNullOrWhiteSpace(Search);

    [RelayCommand]
    void Sort(int column)
    {
        SortDescending = SortColumn == column && !SortDescending;
        SortColumn = column;
        Refresh();
    }

    partial void OnSearchChanged(string value) => Refresh();

    async Task Save(string extension, byte[] content, CancellationToken ct)
    {
        var name = ExportFile.Name(report.Id, ranWith!, extension);
        try
        {
            if (await saver.SaveAsync(name, content, ct) is { } path)
                Status = $"Guardado en {path}";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Error = $"No se pudo guardar el archivo: {e.Message}";
        }
    }

    FilterParams? CurrentFilters()
    {
        if (StartDate is not { } start || EndDate is not { } end)
        {
            Error = "Elige las fechas «Desde» y «Hasta».";
            return null;
        }
        var filters = new FilterParams
        {
            StartDate = DateOnly.FromDateTime(start),
            EndDate = DateOnly.FromDateTime(end),
            Customer = ShowCustomer ? Customer : null,
            Product = ShowProduct ? Product : null,
            CustomerCode = NeedsCustomer ? SelectedParty?.Code : null,
            SupplierCode = SearchesSuppliers ? SelectedParty?.Code : null,
            Year = ShowYear ? Year : null,
            BranchId = ShowBranch ? SelectedBranch?.Id : null,
            ProductCode = ShowProductCode ? ProductCode : null,
            AsOfDate = ShowAsOfDate && AsOfDate is { } asOf ? DateOnly.FromDateTime(asOf) : null,
            IncludeZero = ShowIncludeZero && IncludeZero,
            Today = today,
        };
        Error = filters.Error;
        return Error is null ? filters : null;
    }

    void Show(ReportResult shown, FilterParams filters)
    {
        (result, ranWith) = (shown, filters);
        Columns = shown.Columns;
        Search = "";
        Refresh();
        ShowEmpty = shown.Rows.Count == 0;
        ExportCsvCommand.NotifyCanExecuteChanged();
        ExportXlsxCommand.NotifyCanExecuteChanged();
    }

    void Refresh()
    {
        if (result is null) return;
        var rows = result.Rows.Where(Matches);
        if (SortColumn is { } column && column < result.Columns.Count)
            rows = SortDescending
                ? rows.OrderByDescending(r => r[column], CellComparer.Instance)
                : rows.OrderBy(r => r[column], CellComparer.Instance);
        visible = [.. rows];

        GridRows =
        [
            .. visible.Select(r => Row(r, false)),
            .. result.TotalsRow is { } totals && !Searching
                ? [Row(totals, true)]
                : Array.Empty<GridRow>(),
        ];
        Summary = Searching ? $"{Count(visible.Count)} de {Count(result.Rows.Count)} filas"
            : result.Rows.Count == 1 ? "1 fila"
            : $"{Count(result.Rows.Count)} filas";
    }

    bool Matches(object?[] row) => !Searching || row.Select((v, i) =>
            CellFormat.Display(v, result!.Columns[i].Format))
        .Any(text => CellFormat.Culture.CompareInfo.IndexOf(
            text, Search.Trim(), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0);

    GridRow Row(object?[] cells, bool isTotal) =>
        new([.. cells.Select((v, i) => CellFormat.Grid(v, result!.Columns[i].Format))], isTotal);

    static string Count(int n) => n.ToString("N0", CellFormat.Culture);

    /// <summary>Orders cells by value: numbers and dates as such, text the Spanish way.</summary>
    sealed class CellComparer : IComparer<object?>
    {
        public static readonly CellComparer Instance = new();
        static readonly StringComparer Text =
            StringComparer.Create(CellFormat.Culture, CompareOptions.IgnoreCase);

        public int Compare(object? x, object? y) => (x, y) switch
        {
            (null, null) => 0,
            (null, _) => -1,
            (_, null) => 1,
            (decimal a, decimal b) => a.CompareTo(b),
            (DateTime a, DateTime b) => a.CompareTo(b),
            _ => Text.Compare(x.ToString(), y.ToString()),
        };
    }

    static DateTime Day(DateOnly date) => date.ToDateTime(TimeOnly.MinValue);
}
