using Reportes.Core;

namespace Reportes.Export;

public static class ExportFile
{
    public static string Name(string reportId, FilterParams filters, string extension) =>
        $"{reportId}-{filters.Slug}.{extension}";
}
