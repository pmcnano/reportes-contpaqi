using Avalonia.Data.Converters;

namespace Reportes.App.Views;

public static class Converters
{
    public static readonly IValueConverter Upper =
        new FuncValueConverter<string?, string?>(text => text?.ToUpperInvariant());
}
