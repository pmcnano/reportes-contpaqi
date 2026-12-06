using CommunityToolkit.Mvvm.ComponentModel;
using Reportes.Data;

namespace Reportes.App.ViewModels;

/// <summary>Decides which page shows: the connection screen or the reports.</summary>
public partial class MainViewModel(
    IContpaqiServer server,
    SettingsStore store,
    Func<SavedSession, ICompanyData> companyData,
    IFileSaver saver,
    Func<DateOnly> today)
    : ViewModelBase
{
    [ObservableProperty] public partial ViewModelBase? CurrentPage { get; set; }

    /// <summary>Reopens the last session if it still works, else asks for a connection.</summary>
    public async Task StartAsync(CancellationToken ct = default)
    {
        var saved = store.Load();
        if (saved is not { CanConnectUnattended: true })
        {
            ShowConnection(saved);
            return;
        }

        try
        {
            var companies = await server.ListCompaniesAsync(saved.Connection, ct);
            if (companies.Any(c => c.Database.Equals(
                    saved.Company.Database, StringComparison.OrdinalIgnoreCase)))
                ShowReports(saved);
            else
                ShowConnection(saved, CompanyGone(saved.Company));
        }
        catch (ConnectionFailedException e)
        {
            ShowConnection(saved, e.Message);
        }
    }

    void ShowConnection(SavedSession? saved, string? error = null)
    {
        var page = new ConnectionViewModel(server, store, saved, error);
        page.Connected += ShowReports;
        CurrentPage = page;
    }

    void ShowReports(SavedSession session)
    {
        var page = new ReportsViewModel(session, companyData(session), saver, today, server);
        page.ChangeConnectionRequested += () => ShowConnection(session);
        page.CompanyChosen += company =>
        {
            var next = session with { Company = company };
            store.Save(next);
            ShowReports(next);
        };
        CurrentPage = page;
        _ = page.LoadAsync();
    }

    static string CompanyGone(Company company) =>
        $"La empresa {company.DisplayName} ya no está disponible con este usuario. Elige otra.";
}
