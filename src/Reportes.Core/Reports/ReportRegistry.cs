namespace Reportes.Core.Reports;

/// <summary>Every report, in the order the report list shows them.</summary>
public static class ReportRegistry
{
    public static IReadOnlyList<Report> All { get; } =
    [
        new ReporteDeVentas(),
        new ReporteDeCompras(),
        new UnidadesPorProductoPorMes(),
        new VentasPorClientePorMes(),
        new VentasPorProductoPorMes(),
        new UnidadesPorClientePorMes(),
        new UnidadesPorClientePorAnio(),
        new TopClientes(),
        new TopProductos(),
        new ExistenciasPorSucursal(),
    ];
}
