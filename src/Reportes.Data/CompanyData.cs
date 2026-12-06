using Reportes.Core;

namespace Reportes.Data;

/// <summary>What a company's configuration can be chosen from.</summary>
public sealed record CompanyCatalogInfo(
    IReadOnlyList<ConceptStats> Concepts, IReadOnlyList<WarehouseStats> Warehouses);

/// <summary>Everything the reports and configuration screens need from one company.</summary>
public interface ICompanyData
{
    IQueryRunner Db { get; }

    /// <summary>The saved configuration, or the detected defaults when none is saved.</summary>
    Task<CompanyConfig> LoadConfigAsync(CancellationToken ct);
    Task<CompanyConfig> DetectDefaultsAsync(CancellationToken ct);
    Task<CompanyCatalogInfo> LoadCatalogAsync(CancellationToken ct);
    void SaveConfig(CompanyConfig config);
    void ResetConfig();
    SavedFilters? LoadFilters(string reportId);
    void SaveFilters(string reportId, SavedFilters filters);
}

public sealed class SqlCompanyData(SavedSession session, SettingsStore store) : ICompanyData
{
    string Server => session.Connection.Server;
    string Database => session.Company.Database;

    public IQueryRunner Db { get; } =
        new SqlQueryRunner(session.Connection, session.Company.Database);

    public async Task<CompanyConfig> LoadConfigAsync(CancellationToken ct) =>
        store.LoadConfig(Server, Database) ?? await DetectDefaultsAsync(ct);

    public Task<CompanyConfig> DetectDefaultsAsync(CancellationToken ct) =>
        CompanyCatalog.DetectDefaultsAsync(Db, ct);

    public async Task<CompanyCatalogInfo> LoadCatalogAsync(CancellationToken ct) => new(
        await CompanyCatalog.ConceptsAsync(Db, ct), await CompanyCatalog.WarehousesAsync(Db, ct));

    public void SaveConfig(CompanyConfig config) => store.SaveConfig(Server, Database, config);

    public void ResetConfig() => store.ResetConfig(Server, Database);

    public SavedFilters? LoadFilters(string reportId) =>
        store.LoadFilters(Server, Database, reportId);

    public void SaveFilters(string reportId, SavedFilters filters) =>
        store.SaveFilters(Server, Database, reportId, filters);
}
