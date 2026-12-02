namespace Makoto.Api.Models;

/// <summary>
/// T2-20 · Registro de accesos al panel (auditoría): inicios de sesión, fallos, bloqueos, cierres,
/// cambios de contraseña y de usuarios. Solo del personal del estudio, nunca de participantes.
/// </summary>
public class AccesoAdmin
{
    public long Id { get; set; }
    public DateTime FechaUtc { get; set; }
    public string Usuario { get; set; } = "";       // el nombre escrito (aunque no exista)
    public string Evento { get; set; } = "";        // ver RegistroAccesos.Eventos
    public string? Ip { get; set; }
    public string? Detalle { get; set; }
}
