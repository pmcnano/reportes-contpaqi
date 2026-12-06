using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Reportes.Core;
using Reportes.Core.Reports;
using Reportes.Data;

namespace Reportes.App.ViewModels;

public sealed partial class ReportEntry(Report report, Action<ReportEntry> open)
    : ObservableObject
{
    public Report Report { get; } = report;
    public string Title => Report.Title;
    public string Description => Report.Description;
    [ObservableProperty] public partial bool IsSelected { get; set; }

    [RelayCommand]
    void Open() => open(this);
}

public sealed record ReportSection(string Title, IReadOnlyList<ReportEntry> Entries);

/// <summary>One company: the dashboard, the report list and the open report.</summary>
public partial class ReportsViewModel(
    SavedSession session, ICompanyData data, IFileSaver saver, Func<DateOnly> today,
    IContpaqiServer? server = null)
    : ViewModelBase
{
    readonly Dictionary<Report, ReportViewModel> opened = [];
    CompanyConfig? config;
    ViewModelBase? beforeConfig;

    public SavedSession Session { get; } = session;
    public IReadOnlyList<Report> Reports { get; } = ReportRegistry.All;

    public IReadOnlyList<ReportSection> Sections => field ??=
    [
        Section("Reportes", ReportCategory.Standard),
        Section("Análisis", ReportCategory.Analysis),
    ];

    ReportSection Section(string title, ReportCategory category) => new(
        title,
        [.. Reports.Where(r => r.Category == category).Select(r => new ReportEntry(r, Open))]);

    public event Action? ChangeConnectionRequested;

    /// <summary>Another company of the same server was picked in the sidebar.</summary>
    public event Action<Company>? CompanyChosen;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanSwitchCompany))]
    public partial IReadOnlyList<Company> Companies { get; set; } = [];

    public bool CanSwitchCompany => Companies.Count > 1;
    [ObservableProperty] public partial Company? CurrentCompany { get; set; } = session.Company;

    [ObservableProperty] public partial bool IsLoading { get; set; }
    [ObservableProperty] public partial string? Error { get; set; }

    /// <summary>What the main area shows: the dashboard, a report or the configuration.</summary>
    [ObservableProperty] public partial ViewModelBase? Page { get; set; }

    [ObservableProperty] public partial bool IsDashboardSelected { get; set; }
    [ObservableProperty] public partial Report? SelectedReport { get; set; }
    [ObservableProperty] public partial ReportViewModel? CurrentReport { get; set; }
    [ObservableProperty] public partial DashboardViewModel? Dashboard { get; set; }
    [ObservableProperty] public partial ConfigViewModel? ConfigPage { get; set; }

    /// <summary>Reads the company's configuration, then opens the dashboard.</summary>
    public async Task LoadAsync(CancellationToken ct = default)
    {
        IsLoading = true;
        try
        {
            config = await data.LoadConfigAsync(ct);
            ShowDashboard();
            await LoadCompaniesAsync(ct);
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

    // Only for switching; if the list can't be read, the reports still work.
    async Task LoadCompaniesAsync(CancellationToken ct)
    {
        if (server is null) return;
        try
        {
            Companies = await server.ListCompaniesAsync(Session.Connection, ct);
            CurrentCompany = Companies.FirstOrDefault(IsCurrent) ?? Session.Company;
        }
        catch (ConnectionFailedException)
        {
            Companies = [];
        }
    }

    bool IsCurrent(Company company) => company.Database.Equals(
        Session.Company.Database, StringComparison.OrdinalIgnoreCase);

    partial void OnCurrentCompanyChanged(Company? value)
    {
        if (value is not null && !IsCurrent(value)) CompanyChosen?.Invoke(value);
    }

    [RelayCommand]
    void ShowDashboard()
    {
        if (config is null) return;
        if (Dashboard is null)
        {
            Dashboard = new DashboardViewModel(data.Db, config, today());
            _ = Dashboard.LoadCommand.ExecuteAsync(null);
        }
        Select(dashboard: true, report: null);
        Page = Dashboard;
    }

    partial void OnSelectedReportChanged(Report? value) => Show(value);

    // Each report keeps its filters and result while you move around.
    void Show(Report? value)
    {
        if (value is null || config is null) return;
        if (!opened.TryGetValue(value, out var page))
        {
            opened[value] = page = new ReportViewModel(
                value, data.Db, config, saver, today(), data.LoadFilters(value.Id),
                filters => data.SaveFilters(value.Id, filters));
            _ = page.RunCommand.ExecuteAsync(null);
        }
        Select(dashboard: false, report: value);
        (CurrentReport, Page) = (page, page);
    }

    void Select(bool dashboard, Report? report)
    {
        (IsDashboardSelected, ConfigPage) = (dashboard, null);
        foreach (var entry in Sections.SelectMany(s => s.Entries))
            entry.IsSelected = entry.Report == report;
    }

    void Open(ReportEntry entry)
    {
        if (SelectedReport == entry.Report) Show(entry.Report);
        else SelectedReport = entry.Report;
    }

    [RelayCommand]
    void OpenConfig()
    {
        if (config is null) return;
        var page = new ConfigViewModel(data, config);
        page.Closed += CloseConfig;
        beforeConfig = Page is ConfigViewModel ? beforeConfig : Page;
        (ConfigPage, Page) = (page, page);
        _ = page.LoadAsync();
    }

    // Saved choices change what everything counts, so the dashboard and reports start over.
    void CloseConfig(CompanyConfig? saved)
    {
        ConfigPage = null;
        if (saved is not null)
        {
            config = saved;
            opened.Clear();
            Dashboard = null;
        }
        if (beforeConfig is ReportViewModel && SelectedReport is { } report) Show(report);
        else ShowDashboard();
    }

    [RelayCommand]
    void ChangeConnection() => ChangeConnectionRequested?.Invoke();
}
