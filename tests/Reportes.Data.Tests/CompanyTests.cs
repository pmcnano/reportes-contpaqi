using Reportes.Data;

namespace Reportes.Data.Tests;

public class CompanyTests
{
    [Theory]
    [InlineData(@"C:\Compac\Empresas\adDISTRIBUIDORA_VALLE", "adDISTRIBUIDORA_VALLE")]
    [InlineData(@"C:\Compac\Empresas\adPRUEBA\", "adPRUEBA")]
    [InlineData(@"  D:/Datos/adEMPRESA  ", "adEMPRESA")]
    public void TheDatabaseIsTheLastFolderOfTheDataPath(string dataPath, string expected) =>
        Assert.Equal(expected, Company.DatabaseFromDataPath(dataPath));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ABlankDataPathHasNoDatabase(string dataPath) =>
        Assert.Null(Company.DatabaseFromDataPath(dataPath));

    [Fact]
    public void DisplaysTheNameWithTheDatabaseBecauseNamesRepeat() =>
        Assert.Equal(
            "DISTRIBUIDORA DEL VALLE (adPRUEBA)",
            new Company(2, "DISTRIBUIDORA DEL VALLE", "adPRUEBA").DisplayName);
}

public class CompanyListTests
{
    static readonly string[] Databases = ["adDISTRIBUIDORA_VALLE", "adPRUEBA", "adOTRA"];

    [Fact]
    public void KeepsOnlyCompaniesWhoseDatabaseTheLoginCanOpen()
    {
        CompanyRow[] rows =
        [
            new(1, "(Predeterminada)", @"c:\CompacW\Empresas\Predeterminada"),
            new(3, "DISTRIBUIDORA DEL VALLE", @"C:\Compac\Empresas\adDISTRIBUIDORA_VALLE"),
            new(9, "SIN RUTA", ""),
        ];

        var companies = Company.ListFrom(rows, Databases);

        Assert.Equal(
            [new Company(3, "DISTRIBUIDORA DEL VALLE", "adDISTRIBUIDORA_VALLE")], companies);
    }

    [Fact]
    public void MatchesDatabaseNamesIgnoringCase()
    {
        CompanyRow[] rows = [new(4, "OTRA", @"C:\Compac\Empresas\ADOTRA")];

        Assert.Single(Company.ListFrom(rows, Databases));
    }

    [Fact]
    public void SortsByNameThenDatabase()
    {
        CompanyRow[] rows =
        [
            new(3, "DISTRIBUIDORA DEL VALLE", @"C:\Compac\Empresas\adPRUEBA"),
            new(5, "ACME", @"C:\Compac\Empresas\adOTRA"),
            new(2, "DISTRIBUIDORA DEL VALLE", @"C:\Compac\Empresas\adDISTRIBUIDORA_VALLE"),
        ];

        var companies = Company.ListFrom(rows, Databases);

        Assert.Equal([5, 2, 3], companies.Select(c => c.Id));
    }
}
