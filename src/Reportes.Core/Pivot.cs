namespace Reportes.Core;

/// <summary>A long-form row: label values (name + code), the pivoted value, the amount.</summary>
public sealed record PivotRow<TCol>(IReadOnlyList<string> RowKey, TCol Column, decimal Value);

/// <summary>Turns long-form rows into a wide table with a Total column and a totals row.</summary>
public static class Pivot
{
    public const string TotalLabel = "Total";

    public static ReportResult Build<TCol>(
        IEnumerable<PivotRow<TCol>> rows,
        IReadOnlyList<string> rowLabels,
        ColumnFormat valueFormat,
        Func<TCol, string>? columnLabel = null,
        IReadOnlyList<TCol>? forceColumns = null)
        where TCol : notnull
    {
        var input = rows.ToList();
        columnLabel ??= c => c.ToString() ?? "";

        var columnValues = forceColumns ?? input.Select(r => r.Column).Distinct().Order().ToList();
        var rowKeys = input
            .Select(r => r.RowKey)
            .DistinctBy(Key)
            .OrderBy(Key, StringComparer.Ordinal)
            .ToList();

        var cells = new Dictionary<(string, TCol), decimal>();
        foreach (var r in input)
        {
            var cell = (Key(r.RowKey), r.Column);
            cells[cell] = cells.GetValueOrDefault(cell) + r.Value;
        }

        var valueLabels = columnValues.Select(columnLabel).Append(TotalLabel);
        var columns = rowLabels.Select(l => new Column(l, l))
            .Concat(valueLabels.Select(l => new Column(l, l, valueFormat)))
            .ToList();

        var columnTotals = new decimal[columnValues.Count];
        var dataRows = rowKeys.Select(key =>
        {
            var values = columnValues.Select(c => cells.GetValueOrDefault((Key(key), c))).ToArray();
            for (var i = 0; i < values.Length; i++) columnTotals[i] += values[i];
            return (object?[])[.. key, .. values.Cast<object?>(), values.Sum()];
        }).ToList();

        object?[] totalsRow =
        [
            TotalLabel,
            .. Enumerable.Repeat<object?>("", rowLabels.Count - 1),
            .. columnTotals.Cast<object?>(),
            columnTotals.Sum(),
        ];

        return new ReportResult(columns, dataRows, totalsRow);
    }

    // Unit separator: can't appear in CONTPAQi names or codes, so joined keys never collide.
    static string Key(IReadOnlyList<string> rowKey) => string.Join('\u001f', rowKey);
}
