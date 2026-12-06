using Reportes.Core;
using Reportes.Data;

namespace Reportes.Data.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    // Reversible stand-in for DPAPI, so tests run on any OS.
    sealed class ReversingVault : IPasswordVault
    {
        public string? Protect(string password) => new(password.Reverse().ToArray());
        public string? Unprotect(string stored) => new(stored.Reverse().ToArray());
    }

    readonly string directory = Directory.CreateTempSubdirectory("reportes-tests").FullName;
    string SettingsPath => Path.Combine(directory, "sub", "settings.json");

    static readonly SavedSession Session = new(
        new ConnectionInfo("SERVIDOR\\COMPAC", AuthMode.SqlServer, "lector", "s3cr3t"),
        new Company(3, "DISTRIBUIDORA DEL VALLE", "adDISTRIBUIDORA_VALLE"));

    public void Dispose() => Directory.Delete(directory, recursive: true);

    [Fact]
    public void LoadsNothingBeforeTheFirstSave() =>
        Assert.Null(new SettingsStore(SettingsPath, new ReversingVault()).Load());

    [Fact]
    public void RoundTripsTheLastSession()
    {
        var store = new SettingsStore(SettingsPath, new ReversingVault());

        store.Save(Session);

        Assert.Equal(Session, store.Load());
    }

    [Fact]
    public void NeverWritesThePasswordInPlainText()
    {
        new SettingsStore(SettingsPath, new ReversingVault()).Save(Session);

        Assert.DoesNotContain("s3cr3t", File.ReadAllText(SettingsPath));
    }

    [Fact]
    public void WithoutAVaultTheSessionIsSavedWithoutItsPassword()
    {
        var store = new SettingsStore(SettingsPath, new NoPasswordVault());

        store.Save(Session);
        var loaded = store.Load();

        Assert.Equal(Session.Connection with { Password = "" }, loaded?.Connection);
        Assert.Equal(Session.Company, loaded?.Company);
        Assert.DoesNotContain("s3cr3t", File.ReadAllText(SettingsPath));
    }

    [Fact]
    public void APasswordThatCanNoLongerBeDecryptedLoadsAsEmpty()
    {
        new SettingsStore(SettingsPath, new ReversingVault()).Save(Session);

        var loaded = new SettingsStore(SettingsPath, new NoPasswordVault()).Load();

        Assert.Equal("", loaded?.Connection.Password);
    }

    [Fact]
    public void ACorruptFileLoadsAsNothingInsteadOfCrashing()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        File.WriteAllText(SettingsPath, "{ not json");

        Assert.Null(new SettingsStore(SettingsPath, new ReversingVault()).Load());
    }

    static readonly CompanyConfig Config = new(
        SalesConcepts: [10, 11], DetailConcepts: [10, 11, 20], NegativeConcepts: [20],
        PurchaseConcepts: [40], Branches: [new Branch(1, "NORTE")]);

    [Fact]
    public void HasNoCompanyConfigurationUntilOneIsSaved() =>
        Assert.Null(
            new SettingsStore(SettingsPath, new ReversingVault())
                .LoadConfig("SERVIDOR", "adVALLE"));

    [Fact]
    public void RoundTripsACompanysConfiguration()
    {
        var store = new SettingsStore(SettingsPath, new ReversingVault());

        store.SaveConfig("SERVIDOR\\COMPAC", "adVALLE", Config);
        var loaded = store.LoadConfig("SERVIDOR\\COMPAC", "adVALLE");

        Assert.Equal(Config.SalesConcepts, loaded?.SalesConcepts);
        Assert.Equal(Config.DetailConcepts, loaded?.DetailConcepts);
        Assert.Equal(Config.NegativeConcepts, loaded?.NegativeConcepts);
        Assert.Equal(Config.PurchaseConcepts, loaded?.PurchaseConcepts);
        Assert.Equal(Config.Branches, loaded?.Branches);
    }

    [Fact]
    public void KeysConfigurationsByServerAndDatabaseIgnoringCaseAndSpaces()
    {
        var store = new SettingsStore(SettingsPath, new ReversingVault());

        store.SaveConfig("servidor\\compac", "adVALLE", Config);

        Assert.NotNull(store.LoadConfig(" SERVIDOR\\COMPAC ", "ADVALLE"));
        Assert.Null(store.LoadConfig("SERVIDOR\\COMPAC", "adPRUEBA"));
        Assert.Null(store.LoadConfig("OTRO", "adVALLE"));
    }

    [Fact]
    public void SavingTheSessionKeepsCompanyConfigurationsAndViceVersa()
    {
        var store = new SettingsStore(SettingsPath, new ReversingVault());

        store.SaveConfig("SERVIDOR", "adVALLE", Config);
        store.Save(Session);
        store.SaveConfig("SERVIDOR", "adPRUEBA", Config);

        Assert.NotNull(store.LoadConfig("SERVIDOR", "adVALLE"));
        Assert.Equal(Session, store.Load());
    }

    [Fact]
    public void ResettingForgetsOnlyThatCompanysConfiguration()
    {
        var store = new SettingsStore(SettingsPath, new ReversingVault());
        store.SaveConfig("SERVIDOR", "adVALLE", Config);
        store.SaveConfig("SERVIDOR", "adPRUEBA", Config);

        store.ResetConfig("SERVIDOR", "adVALLE");

        Assert.Null(store.LoadConfig("SERVIDOR", "adVALLE"));
        Assert.NotNull(store.LoadConfig("SERVIDOR", "adPRUEBA"));
    }

    static readonly SavedFilters Filters = new()
    {
        Preset = "Este año", Customer = "ABARROTES", BranchId = 3, PartyCode = "C026",
        PartyName = "COMERCIAL SA", Year = 2025, IncludeZero = true,
    };

    [Fact]
    public void RemembersEachReportsFiltersPerCompany()
    {
        var store = new SettingsStore(SettingsPath, new ReversingVault());

        store.SaveFilters("SERVIDOR", "adVALLE", "reporte_de_ventas", Filters);
        store.SaveFilters("SERVIDOR", "adOTRA", "reporte_de_ventas", Filters with { BranchId = 1 });

        Assert.Equal(Filters, store.LoadFilters("servidor", "ADVALLE", "reporte_de_ventas"));
        Assert.Equal(1, store.LoadFilters("SERVIDOR", "adOTRA", "reporte_de_ventas")?.BranchId);
        Assert.Null(store.LoadFilters("SERVIDOR", "adVALLE", "top_clientes"));
    }

    [Fact]
    public void FiltersSurviveSavingTheSessionAndConfiguration()
    {
        var store = new SettingsStore(SettingsPath, new ReversingVault());

        store.SaveFilters("SERVIDOR", "adVALLE", "reporte_de_ventas", Filters);
        store.Save(Session);
        store.SaveConfig("SERVIDOR", "adVALLE", Config);

        Assert.Equal(Filters, store.LoadFilters("SERVIDOR", "adVALLE", "reporte_de_ventas"));
    }

    [Theory]
    [InlineData(AuthMode.SqlServer, "s3cr3t", true)]
    [InlineData(AuthMode.SqlServer, "", false)]
    [InlineData(AuthMode.Windows, "", true)]
    public void KnowsWhenItCanConnectWithoutAskingTheUser(AuthMode auth, string password, bool can)
    {
        var session = Session with
        {
            Connection = Session.Connection with { Auth = auth, Password = password },
        };

        Assert.Equal(can, session.CanConnectUnattended);
    }
}
