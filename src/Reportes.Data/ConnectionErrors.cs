using Microsoft.Data.SqlClient;

namespace Reportes.Data;

/// <summary>SqlClient connection failures in Spanish a non-technical user can act on.</summary>
public static class ConnectionErrors
{
    public static string Describe(SqlException e) => Describe(e.Number, e.Message);

    public static string Describe(int number, string message) => number switch
    {
        18456 => "Usuario o contraseña incorrectos.",
        4060 or 916 =>
            "El usuario no tiene acceso a la base de datos de la empresa, " +
            "o la base ya no existe.",
        208 when message.Contains("CompacWAdmin") =>
            "Este servidor no tiene CONTPAQi: no se encontró la base CompacWAdmin " +
            "con la lista de empresas.",
        11001 => "No se encontró el servidor. Revisa el nombre o escribe su dirección IP.",
        // SqlClient reports "instance not found" as number 0 or -1; only the message tells.
        _ when message.Contains("error: 26") =>
            "No se encontró la instancia de SQL Server. Revisa el nombre (SERVIDOR\\INSTANCIA). " +
            "Si el servicio SQL Server Browser está apagado o el puerto UDP 1434 está bloqueado, " +
            "escribe el servidor con su puerto, por ejemplo SERVIDOR,1433.",
        258 or -2 or 53 or 40 or 10060 or 10061 =>
            "No se pudo conectar con el servidor. Revisa que este equipo esté en la red de la " +
            "oficina (o conectado a la VPN), que el servidor esté encendido y que su firewall " +
            "permita el puerto de SQL Server (normalmente 1433).",
        _ => $"No se pudo conectar: {message}",
    };
}
