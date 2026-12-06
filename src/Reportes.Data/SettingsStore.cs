using System.Text.Json;
using System.Text.Json.Serialization;
using Reportes.Core;

namespace Reportes.Data;

/// <summary>The last connection and company, to reopen straight into the reports.</summary>
public sealed record SavedSession(ConnectionInfo Connection, Company Company)
{
    public bool CanConnectUnattended =>
        Connection.Auth == AuthMode.Windows || Connection.Password.Length > 0;
}

/// <summary>
/// One JSON file, by default %APPDATA%\ContpaqiReportes\settings.json: the last session and
/// each company's configuration, keyed by server and database.
/// </summary>
public sealed class SettingsStore(string path, IPasswordVault vault)
{
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ContpaqiReportes", "settings.json");

    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    sealed record SettingsFile(
        SessionEntry? Session, Dictionary<string, CompanyConfig>? Companies,
        Dictionary<string, SavedFilters>? Filters = null);

    sealed record SessionEntry(
        string Server, AuthMode Auth, string User, string? ProtectedPassword,
        int CompanyId, string CompanyName, string Database);

    public SavedSession? Load()
    {
        if (Read().Session is not { } entry) return null;

        var password = entry.ProtectedPassword is { } p ? vault.Unprotect(p) : null;
        return new SavedSession(
            new ConnectionInfo(entry.Server, entry.Auth, entry.User, password ?? ""),
            new Company(entry.CompanyId, entry.CompanyName, entry.Database));
    }

    public void Save(SavedSession session)
    {
        var (connection, company) = (session.Connection, session.Company);
        var password = connection.Auth == AuthMode.SqlServer && connection.Password.Length > 0
            ? vault.Protect(connection.Password)
            : null;
        var entry = new SessionEntry(
            connection.Server.Trim(), connection.Auth, connection.User, password,
            company.Id, company.Name, company.Database);
        Write(Read() with { Session = entry });
    }

    public CompanyConfig? LoadConfig(string server, string database) =>
        Read().Companies?.GetValueOrDefault(Key(server, database));

    public void SaveConfig(string server, string database, CompanyConfig config)
    {
        var file = Read();
        var companies = new Dictionary<string, CompanyConfig>(file.Companies ?? [])
        {
            [Key(server, database)] = config,
        };
        Write(file with { Companies = companies });
    }

    public void ResetConfig(string server, string database)
    {
        var file = Read();
        var companies = new Dictionary<string, CompanyConfig>(file.Companies ?? []);
        companies.Remove(Key(server, database));
        Write(file with { Companies = companies });
    }

    public SavedFilters? LoadFilters(string server, string database, string reportId) =>
        Read().Filters?.GetValueOrDefault($"{Key(server, database)}|{reportId}");

    public void SaveFilters(string server, string database, string reportId, SavedFilters filters)
    {
        var file = Read();
        var all = new Dictionary<string, SavedFilters>(file.Filters ?? [])
        {
            [$"{Key(server, database)}|{reportId}"] = filters,
        };
        Write(file with { Filters = all });
    }

    static string Key(string server, string database) =>
        $"{server.Trim().ToUpperInvariant()}|{database.Trim().ToUpperInvariant()}";

    SettingsFile Read()
    {
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<SettingsFile>(File.ReadAllText(path), Json)
                    ?? new SettingsFile(null, null);
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            // A broken settings file shouldn't stop the app from opening.
        }
        return new SettingsFile(null, null);
    }

    void Write(SettingsFile file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(file, Json));
        File.Move(temp, path, overwrite: true);
    }
}
