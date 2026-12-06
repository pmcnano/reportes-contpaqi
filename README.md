# Reportes para CONTPAQi

Aplicación de escritorio para Windows que muestra reportes de ventas, compras e inventario de
cualquier empresa de **CONTPAQi Comercial**, con exportación a Excel y CSV. Se conecta al
SQL Server donde está CONTPAQi y **solo lee** información: no modifica nada ni guarda datos
de tu negocio fuera de tu equipo.

> Proyecto independiente, sin relación con CONTPAQi ni con Computación en Acción. CONTPAQi es
> una marca registrada de sus respectivos dueños.

![Tablero](docs/capturas/tablero.png)

## Qué incluye

**Tablero.** Ventas, unidades y clientes del año contra el mismo periodo del año anterior,
ventas por mes y los 10 productos y clientes principales.

**Reportes**

| Reporte | Qué muestra |
|---|---|
| Reporte de Ventas | Cada partida facturada con cliente, folio, precio e importe; las devoluciones restan. |
| Reporte de Compras | Cada partida comprada con proveedor, folio, precio e importe. |
| Unidades x Producto x Mes | Unidades vendidas por producto y mes, con la existencia actual. |
| $ x Cliente x Mes | Importe comprado por cada cliente, mes por mes. |
| Unidades x Cliente x Mes | Qué productos compró un cliente en el año, mes por mes. |
| Unidades x Cliente x Año | Historial de unidades de un cliente, año por año. |
| Existencias x Producto x Sucursal | Existencia en cada sucursal, costo unitario y valor del inventario. |
| $ x Producto x Mes | Importe vendido de cada producto, mes por mes. |
| Top Clientes / Top Productos | Los 20 clientes y productos principales del periodo. |

En todos puedes filtrar (fechas, cliente, producto, sucursal…), ordenar por cualquier columna,
buscar dentro de los resultados, copiar filas con Ctrl+C y exportar a **Excel** o **CSV**. Cada
reporte recuerda los últimos filtros que usaste.

![Reporte de Ventas](docs/capturas/reporte.png)

## Instalación

1. Descarga `ContpaqiReportes.exe` de la última versión en
   [Releases](../../releases). No necesita instalarse.
2. Ábrelo. Como el archivo todavía no está firmado, Windows puede mostrar un aviso de
   SmartScreen la primera vez: elige **Más información → Ejecutar de todas formas**.

Requisitos: Windows 10 u 11 de 64 bits, y acceso por red al SQL Server de CONTPAQi.

## Primer uso

1. **Servidor:** el nombre del SQL Server de CONTPAQi, normalmente `SERVIDOR\COMPAC`. Si no lo
   encuentra, prueba con la IP y el puerto, por ejemplo `192.168.1.10,1433`.
2. **Usuario y contraseña** de SQL Server, o marca *Usar autenticación de Windows*.
3. **Probar conexión**, elige la empresa y **Entrar**.

La próxima vez la aplicación entra directo. Para cambiar de empresa usa la lista en la parte
inferior del menú; para cambiar de servidor, *Cambiar conexión*.

![Conexión](docs/capturas/conexion.png)

## Configuración por empresa

Cada empresa registra sus ventas con conceptos distintos. La aplicación detecta unos valores
iniciales a partir del tipo de documento de CONTPAQi:

- **Ventas:** los conceptos de factura que se han usado (sin Carta Porte).
- **Reporte de Ventas:** además, las devoluciones sobre venta, que restan.
- **Compras:** los conceptos de compra que se han usado.
- **Sucursales:** los almacenes que facturaron en el último año.

Puedes ajustarlos en **Configurar conceptos y sucursales**. La pantalla muestra cuántos
documentos usa cada concepto, para distinguir los vigentes de los que ya no se usan.

![Configuración](docs/capturas/configuracion.png)

## Seguridad y privacidad

- La aplicación solo ejecuta consultas de lectura.
- La configuración se guarda en `%APPDATA%\ContpaqiReportes\settings.json`. La contraseña se
  guarda cifrada con DPAPI de Windows: solo tu usuario, en ese equipo, puede leerla.
- Recomendamos conectarse con un usuario de SQL Server de **solo lectura** en lugar de `sa`.
  En el servidor, para `CompacWAdmin` y para cada base de datos de empresa:

  ```sql
  CREATE LOGIN reportes WITH PASSWORD = '<contraseña>';
  USE CompacWAdmin;
  CREATE USER reportes FOR LOGIN reportes;
  ALTER ROLE db_datareader ADD MEMBER reportes;
  USE adEMPRESA;  -- repite para cada empresa
  CREATE USER reportes FOR LOGIN reportes;
  ALTER ROLE db_datareader ADD MEMBER reportes;
  ```

  La lista de empresas solo muestra las que ese usuario puede abrir.

## Problemas comunes

| Mensaje | Qué revisar |
|---|---|
| *No se pudo conectar con el servidor* | Que el equipo esté en la misma red (o en la VPN), que el servidor esté encendido y que el firewall permita el puerto de SQL Server (normalmente 1433). |
| *No se encontró la instancia* | El nombre `SERVIDOR\INSTANCIA`. Si el servicio SQL Server Browser está apagado o el puerto UDP 1434 bloqueado, escribe el servidor con su puerto: `SERVIDOR,1433`. |
| *Usuario o contraseña incorrectos* | Los datos del usuario de SQL Server. |
| *El usuario no tiene acceso a ninguna empresa* | Que el usuario tenga acceso de lectura a `CompacWAdmin` y a las bases de las empresas. |

¿Encontraste un error o tienes una idea? Abre un [issue](../../issues).

## Desarrollo

Hecha con .NET 10 y [Avalonia](https://avaloniaui.net), así que se desarrolla y prueba en
macOS o Linux y se publica para Windows.

```sh
dotnet run --project src/Reportes.App   # abrir la aplicación
dotnet test                             # todas las pruebas
```

Las pruebas de la aplicación dibujan las pantallas reales sin ventana; con
`REPORTES_SCREENSHOTS=<carpeta>` guardan cada pantalla como PNG.

| Proyecto | Contenido |
|---|---|
| `src/Reportes.Core` | Reportes y su SQL, tabla dinámica, filtros, formatos, tablero |
| `src/Reportes.Data` | Conexión con SqlClient, lista de empresas, configuración guardada |
| `src/Reportes.Export` | Exportación a CSV y Excel |
| `src/Reportes.App` | Pantallas (Avalonia) y sus view models |
| `tools/Reportes.Cli` | Ejecuta reportes contra un servidor real sin abrir la aplicación |

La herramienta de línea de comandos toma la conexión de `REPORTES_SERVER`, `REPORTES_USER` y
`REPORTES_PASSWORD`:

```sh
dotnet run --project tools/Reportes.Cli -- empresas
dotnet run --project tools/Reportes.Cli -- reporte reporte_de_ventas adEMPRESA \
  --desde 2026-01-01 --hasta 2026-12-31 --csv ventas.csv
```

Para generar el ejecutable de Windows (un solo `.exe` con todo incluido):

```sh
dotnet publish src/Reportes.App -c Release -r win-x64 -o publish/win-x64
```

Cada etiqueta `v*` (por ejemplo `v0.1.0`) publica automáticamente una versión con el `.exe`
en Releases.

## Licencia

[MIT](LICENSE).
