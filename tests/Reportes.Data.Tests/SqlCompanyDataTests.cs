using Reportes.Core;
using Reportes.Data;

namespace Reportes.Data.Tests;

public sealed class SqlCompanyDataTests : IDisposable
{
    readonly string directory = Directory.CreateTempSubdirectory("reportes-company").FullName;

    // Nothing listens here, so any query would fail: the saved configuration must not need one.
    static readonly SavedSession Unreachable = new(
        new ConnectionInfo("127.0.0.1,1", AuthMode.SqlServer, "lector", "x"),
        new Company(3, "VALLE", "adVALLE"));

    static readonly CompanyConfig Saved = new([1], [1, 2], [2], [9], [new Branch(1, "NORTE")]);

    public void Dispose() => Directory.Delete(directory, recursive: true);

    SettingsStore Store => new(Path.Combine(directory, "settings.json"), new NoPasswordVault());

    [Fact]
    public async Task UsesTheSavedConfigurationWithoutAskingTheDatabase()
    {
        Store.SaveConfig("127.0.0.1,1", "adVALLE", Saved);

        var config = await new SqlCompanyData(Unreachable, Store).LoadConfigAsync(default);

        Assert.Equal(Saved.Branches, config.Branches);
        Assert.Equal(Saved.DetailConcepts, config.DetailConcepts);
    }

    [Fact]
    public void RemembersReportFiltersForItsCompany()
    {
        var data = new SqlCompanyData(Unreachable, Store);

        data.SaveFilters("top_clientes", new SavedFilters { BranchId = 3 });

        Assert.Equal(3, data.LoadFilters("top_clientes")?.BranchId);
        Assert.Equal(3, Store.LoadFilters("127.0.0.1,1", "adVALLE", "top_clientes")?.BranchId);
    }

    [Fact]
    public void SavesAndResetsTheConfigurationForItsCompany()
    {
        var data = new SqlCompanyData(Unreachable, Store);

        data.SaveConfig(Saved);
        Assert.NotNull(Store.LoadConfig("127.0.0.1,1", "adVALLE"));

        data.ResetConfig();
        Assert.Null(Store.LoadConfig("127.0.0.1,1", "adVALLE"));
    }
}
