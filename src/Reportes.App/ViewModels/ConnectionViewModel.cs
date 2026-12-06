using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Reportes.Data;

namespace Reportes.App.ViewModels;

/// <summary>Server and login, "Probar conexión", then pick the company.</summary>
public partial class ConnectionViewModel : ViewModelBase
{
    readonly IContpaqiServer server;
    readonly SettingsStore store;
    readonly string? savedDatabase;

    public ConnectionViewModel(
        IContpaqiServer server, SettingsStore store, SavedSession? saved, string? error = null)
    {
        (this.server, this.store) = (server, store);
        if (saved is { Connection: var c })
        {
            (Server, User, Password) = (c.Server, c.User, c.Password);
            UseWindowsAuth = c.Auth == AuthMode.Windows;
            savedDatabase = saved.Company.Database;
        }
        Error = error;
    }

    public event Action<SavedSession>? Connected;

    public static bool IsWindowsAuthAvailable => OperatingSystem.IsWindows();

    [ObservableProperty] public partial string Server { get; set; } = "";
    [ObservableProperty] public partial string User { get; set; } = "";
    [ObservableProperty] public partial string Password { get; set; } = "";
    [ObservableProperty] public partial bool UseWindowsAuth { get; set; }
    [ObservableProperty] public partial string? Error { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasCompanies))]
    public partial IReadOnlyList<Company> Companies { get; set; } = [];

    public bool HasCompanies => Companies.Count > 0;

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(ContinueCommand))]
    public partial Company? SelectedCompany { get; set; }

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(ContinueCommand))]
    public partial bool IsBusy { get; set; }

    // A company list belongs to the connection that produced it.
    partial void OnServerChanged(string value) => ClearCompanies();
    partial void OnUserChanged(string value) => ClearCompanies();
    partial void OnPasswordChanged(string value) => ClearCompanies();
    partial void OnUseWindowsAuthChanged(bool value) => ClearCompanies();

    [RelayCommand(IncludeCancelCommand = true)]
    async Task TestConnection(CancellationToken ct)
    {
        ClearCompanies();
        Error = MissingField();
        if (Error is not null) return;

        IsBusy = true;
        try
        {
            Companies = await server.ListCompaniesAsync(CurrentConnection(), ct);
            SelectedCompany = PreselectedCompany();
            if (Companies.Count == 0)
                Error = "El usuario no tiene acceso a ninguna empresa de CONTPAQi " +
                    "en este servidor.";
        }
        catch (ConnectionFailedException e)
        {
            Error = e.Message;
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            IsBusy = false;
        }
    }

    bool CanContinue() => SelectedCompany is not null && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanContinue))]
    void Continue()
    {
        var session = new SavedSession(CurrentConnection(), SelectedCompany!);
        store.Save(session);
        Connected?.Invoke(session);
    }

    ConnectionInfo CurrentConnection() => new(
        Server.Trim(),
        UseWindowsAuth ? AuthMode.Windows : AuthMode.SqlServer,
        User.Trim(),
        Password);

    string? MissingField() =>
        string.IsNullOrWhiteSpace(Server) ? "Escribe el nombre del servidor."
        : !UseWindowsAuth && string.IsNullOrWhiteSpace(User) ? "Escribe el usuario de SQL Server."
        : null;

    Company? PreselectedCompany() =>
        Companies.FirstOrDefault(c =>
            string.Equals(c.Database, savedDatabase, StringComparison.OrdinalIgnoreCase))
        ?? (Companies.Count == 1 ? Companies[0] : null);

    void ClearCompanies() => (Companies, SelectedCompany) = ([], null);
}
