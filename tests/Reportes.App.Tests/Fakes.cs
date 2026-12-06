using Reportes.App.ViewModels;
using Reportes.Core;
using Reportes.Data;

namespace Reportes.App.Tests;

sealed class FakeServer : IContpaqiServer
{
    public IReadOnlyList<Company> Companies { get; set; } = [];
    public string? FailWith { get; set; }
    public ConnectionInfo? LastConnection { get; private set; }
    public int Calls { get; private set; }

    public Task<IReadOnlyList<Company>> ListCompaniesAsync(
        ConnectionInfo connection, CancellationToken ct)
    {
        (LastConnection, Calls) = (connection, Calls + 1);
        if (FailWith is { } message) throw new ConnectionFailedException(message, new Exception());
        return Task.FromResult(Companies);
    }
}

// Reversible stand-in for DPAPI, so saved passwords survive a round trip on any OS.
sealed class ReversingVault : IPasswordVault
{
    public string? Protect(string password) => new(password.Reverse().ToArray());
    public string? Unprotect(string stored) => new(stored.Reverse().ToArray());
}

sealed class TempSettings : IDisposable
{
    readonly string directory = Directory.CreateTempSubdirectory("reportes-app-tests").FullName;

    public SettingsStore Store =>
        new(Path.Combine(directory, "settings.json"), new ReversingVault());

    public void Dispose() => Directory.Delete(directory, recursive: true);
}

static class Sample
{
    public static readonly Company GP = new(3, "DISTRIBUIDORA DEL VALLE", "adDISTRIBUIDORA_VALLE");
    public static readonly Company Prueba = new(2, "DISTRIBUIDORA DEL VALLE", "adPRUEBA");

    public static readonly CompanyConfig Config = new(
        SalesConcepts: [10], DetailConcepts: [10, 20], NegativeConcepts: [20],
        PurchaseConcepts: [40], Branches: [new Branch(1, "NORTE"), new Branch(3, "SUR")]);

    public static Dictionary<string, object?> SaleRow(decimal amount) => new()
    {
        ["CCODIGOPRODUCTO"] = "PR103", ["CNOMBREPRODUCTO"] = "FILTROS",
        ["CCODIGOCLIENTE"] = "C019", ["CRAZONSOCIAL"] = "ABARROTES LA ESPERANZA",
        ["CFECHA"] = new DateTime(2026, 1, 6), ["FOLIO_SERIE"] = "1001 A",
        ["CDIASCREDITOCLIENTE"] = 30m, ["CCODIGOALMACEN"] = "2",
        ["CNOMBREALMACEN"] = "SUR", ["CNOMBRECONCEPTO"] = "FACTURA NORTE",
        ["CNOMBREMONEDA"] = "Peso Mexicano", ["CPRECIO"] = 670m,
        ["CUNIDADES"] = 5m, ["CDESCUENTO1"] = 0m, ["CNETO"] = amount,
        ["CIDCONCEPTODOCUMENTO"] = 10m,
    };

    public static readonly SavedSession Session = new(
        new ConnectionInfo("SERVIDOR\\COMPAC", AuthMode.SqlServer, "lector", "s3cr3t"), GP);
}

sealed class FakeQueryRunner : IQueryRunner
{
    public IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows { get; set; } = [];

    /// <summary>Answers for successive queries; Rows answers once these run out.</summary>
    public Queue<IReadOnlyList<IReadOnlyDictionary<string, object?>>> Script { get; } = new();
    public Exception? FailWith { get; set; }
    public IReadOnlyDictionary<string, object?>? LastParameters { get; private set; }
    public string? LastSql { get; private set; }
    public int Calls { get; private set; }

    public Task<IReadOnlyList<IReadOnlyDictionary<string, object?>>> QueryAsync(
        string sql, IReadOnlyDictionary<string, object?> parameters, CancellationToken ct)
    {
        (LastSql, LastParameters, Calls) = (sql, parameters, Calls + 1);
        if (FailWith is { } e) throw e;
        return Task.FromResult(Script.Count > 0 ? Script.Dequeue() : Rows);
    }
}

sealed class FakeCompanyData : ICompanyData
{
    public FakeQueryRunner Runner { get; } = new();
    public IQueryRunner Db => Runner;
    public CompanyConfig Config { get; set; } = Sample.Config;
    public Exception? FailWith { get; set; }

    public CompanyConfig Detected { get; set; } = Sample.Config;
    public CompanyCatalogInfo Catalog { get; set; } = new([], []);
    public CompanyConfig? Saved { get; private set; }
    public bool WasReset { get; private set; }

    public Task<CompanyConfig> LoadConfigAsync(CancellationToken ct) =>
        FailWith is { } e ? Task.FromException<CompanyConfig>(e) : Task.FromResult(Saved ?? Config);

    public Task<CompanyConfig> DetectDefaultsAsync(CancellationToken ct) =>
        Task.FromResult(Detected);

    public Task<CompanyCatalogInfo> LoadCatalogAsync(CancellationToken ct) =>
        FailWith is { } e ? Task.FromException<CompanyCatalogInfo>(e) : Task.FromResult(Catalog);

    public void SaveConfig(CompanyConfig config) => (Saved, WasReset) = (config, false);

    public void ResetConfig() => (Saved, WasReset) = (null, true);

    public Dictionary<string, SavedFilters> Filters { get; } = [];

    public SavedFilters? LoadFilters(string reportId) => Filters.GetValueOrDefault(reportId);

    public void SaveFilters(string reportId, SavedFilters filters) => Filters[reportId] = filters;
}

sealed class FakeFileSaver : IFileSaver
{
    public string? SavedName { get; private set; }
    public byte[]? SavedContent { get; private set; }
    public bool Cancel { get; set; }

    public Task<string?> SaveAsync(string suggestedName, byte[] content, CancellationToken ct)
    {
        if (Cancel) return Task.FromResult<string?>(null);
        (SavedName, SavedContent) = (suggestedName, content);
        return Task.FromResult<string?>($"/Users/alguien/Descargas/{suggestedName}");
    }
}
