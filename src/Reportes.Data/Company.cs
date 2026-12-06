using Reportes.Core;

namespace Reportes.Data;

/// <summary>A raw row of CompacWAdmin.dbo.Empresas.</summary>
public sealed record CompanyRow(int Id, string Name, string DataPath);

/// <summary>A row of CompacWAdmin.dbo.Empresas that has a database on the server.</summary>
public sealed record Company(int Id, string Name, string Database)
{
    public string DisplayName => $"{Name} ({Database})";

    /// <summary>CONTPAQi names the database after the last folder of CRUTADATOS.</summary>
    public static string? DatabaseFromDataPath(string dataPath)
    {
        var folder = dataPath.Trim().TrimEnd('\\', '/');
        var name = folder[(folder.LastIndexOfAny(['\\', '/']) + 1)..];
        return name.Length == 0 ? null : name;
    }

    /// <summary>
    /// Companies whose database is among <paramref name="databases"/> (those the login can open),
    /// named as the server spells them, sorted for a dropdown.
    /// </summary>
    public static IReadOnlyList<Company> ListFrom(
        IEnumerable<CompanyRow> rows, IEnumerable<string> databases)
    {
        var onServer = databases.ToDictionary(d => d, StringComparer.OrdinalIgnoreCase);
        var byName = StringComparer.Create(CellFormat.Culture, ignoreCase: true);

        return rows
            .Select(r => (Row: r, Database: DatabaseFromDataPath(r.DataPath)))
            .Where(x => x.Database is not null && onServer.ContainsKey(x.Database))
            .Select(x => new Company(x.Row.Id, x.Row.Name.Trim(), onServer[x.Database!]))
            .OrderBy(c => c.Name, byName)
            .ThenBy(c => c.Database, byName)
            .ToList();
    }
}
