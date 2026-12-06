using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Layout;
using Avalonia.Media;
using Reportes.App.ViewModels;
using Reportes.Core;

namespace Reportes.App.Views;

/// <summary>Each report has its own columns, so the grid's are built from the result.</summary>
public partial class ReportView : UserControl
{
    static readonly IBrush Ink = new SolidColorBrush(Color.Parse("#101828"));
    static readonly IBrush Subtle = new SolidColorBrush(Color.Parse("#C0C6D0"));
    static readonly IBrush Muted = new SolidColorBrush(Color.Parse("#667085"));

    static readonly IValueConverter TotalWeight = new FuncValueConverter<bool, FontWeight>(
        isTotal => isTotal ? FontWeight.Bold : FontWeight.Normal);

    static readonly IValueConverter DashColor = new FuncValueConverter<string?, IBrush>(
        text => text == "–" ? Subtle : Ink);

    ReportViewModel? watched;

    public ReportView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Watch(DataContext as ReportViewModel);
        // Rows are recycled while scrolling, so the totals style is set each time one loads.
        Grid.LoadingRow += (_, e) =>
            e.Row.Classes.Set("total", e.Row.DataContext is GridRow { IsTotal: true });
        // The view model sorts by the real values; the grid would sort the formatted text.
        Grid.Sorting += (_, e) =>
        {
            e.Handled = true;
            watched?.SortCommand.Execute(Grid.Columns.IndexOf(e.Column));
        };
    }

    void Watch(ReportViewModel? report)
    {
        if (watched is not null) watched.PropertyChanged -= OnReportChanged;
        watched = report;
        if (watched is not null) watched.PropertyChanged += OnReportChanged;
        PartyPicker.AsyncPopulator = watched is null ? null : watched.SearchPartiesAsync;
        BuildColumns();
    }

    void OnReportChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ReportViewModel.Columns) or nameof(ReportViewModel.SortColumn)
            or nameof(ReportViewModel.SortDescending))
            BuildColumns();
    }

    void BuildColumns()
    {
        Grid.Columns.Clear();
        if (watched is null) return;
        for (var i = 0; i < watched.Columns.Count; i++)
        {
            var arrow = watched.SortColumn != i ? "" : watched.SortDescending ? " ↓" : " ↑";
            Grid.Columns.Add(Column(watched.Columns[i], i, arrow));
        }
    }

    static DataGridColumn Column(Column column, int index, string arrow)
    {
        var numeric = column.Format is ColumnFormat.Money or ColumnFormat.Number;
        var alignment = numeric ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        return new DataGridTemplateColumn
        {
            Header = new TextBlock
            {
                Text = column.Label + arrow,
                TextAlignment = numeric ? TextAlignment.Right : TextAlignment.Left,
                Foreground = Muted,
            },
            SortMemberPath = $"Cells[{index}]",
            ClipboardContentBinding = new Binding($"Cells[{index}]"),
            CellTemplate = new FuncDataTemplate<GridRow>((_, _) => new TextBlock
            {
                Margin = new Thickness(10, 0),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = alignment,
                [!TextBlock.TextProperty] = new Binding($"Cells[{index}]"),
                [!TextBlock.FontWeightProperty] =
                    new Binding("IsTotal") { Converter = TotalWeight },
                [!TextBlock.ForegroundProperty] =
                    new Binding($"Cells[{index}]") { Converter = DashColor },
            }),
        };
    }
}
