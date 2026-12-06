namespace Reportes.Core;

public enum ColumnFormat { Text, Number, Money, Date }

public sealed record Column(string Key, string Label, ColumnFormat Format = ColumnFormat.Text);

/// <summary>
/// The one shape every report returns. The grid, CSV and xlsx all render it, so the screen and the
/// exported files can't disagree.
/// </summary>
public sealed record ReportResult(
    IReadOnlyList<Column> Columns,
    IReadOnlyList<object?[]> Rows,
    object?[]? TotalsRow = null);
