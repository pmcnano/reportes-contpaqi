using System.Collections;
using System.Text.RegularExpressions;

namespace Reportes.Data;

public static class SqlParameters
{
    /// <summary>Named values as SqlClient parameters; a list gets one per item.</summary>
    public static (string Sql, IReadOnlyList<(string Name, object Value)> Parameters) Expand(
        string sql, IReadOnlyDictionary<string, object?> values)
    {
        var parameters = new List<(string, object)>();
        foreach (var (name, value) in values)
        {
            if (value is IEnumerable list and not string)
            {
                var items = list.Cast<object>().ToList();
                var names = items.Select((_, i) => $"@{name}{i}").ToList();
                var replacement = names.Count == 0 ? "NULL" : string.Join(", ", names);
                sql = Regex.Replace(sql, $@"@{Regex.Escape(name)}\b", replacement);
                parameters.AddRange(names.Zip(items));
            }
            else
            {
                parameters.Add(($"@{name}", value ?? DBNull.Value));
            }
        }
        return (sql, parameters);
    }
}

public static class SqlValues
{
    public static object? Normalize(object value) => value switch
    {
        DBNull => null,
        double d => (decimal)d,
        float f => (decimal)f,
        int or long or short or byte => Convert.ToDecimal(value),
        _ => value,
    };
}
