using System.Globalization;
using Makoto.Api.Data;
using Makoto.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Makoto.Api.Services.Agente;

/// <summary>
/// D-25 · Ajustes del agente de apoyo emocional que el administrador cambia desde el panel (tabla «ajustes»).
/// Igual que AjustesEstudio (D-22): valen en memoria, se cargan al arrancar y caen a la configuración de Render
/// (Agente__Activo, Agente__Nombre, Agente__MaxTurnos, Agente__ContactoAyuda) si nunca se guardaron.
///
/// El agente nace APAGADO: solo se enciende cuando el tutor aprobó el texto del aviso y el protocolo de crisis.
/// </summary>
public sealed class AjustesAgente(IConfiguration config)
{
    public const string ClaveActivo = "agente.activo";
    public const string ClaveNombre = "agente.nombre";
    public const string ClaveMaxTurnos = "agente.max_turnos";
    public const string ClaveContacto = "agente.contacto_ayuda";

    public const string ContactoPorDefecto =
        "Unidad de Bienestar Estudiantil de la ESPE · Línea 171, opción 6 (salud mental, gratuita) · Emergencias: 911";

    private readonly Lock candado = new();
    private bool? activo;
    private string? nombre;
    private int? maxTurnos;
    private string? contacto;

    public bool Activo { get { lock (candado) return activo ?? config.GetValue("Agente:Activo", false); } }
    public string Nombre { get { lock (candado) return nombre ?? config["Agente:Nombre"] ?? "Aru"; } }
    public int MaxTurnos { get { lock (candado) return Math.Clamp(maxTurnos ?? config.GetValue("Agente:MaxTurnos", 10), 1, 30); } }
    public string ContactoAyuda { get { lock (candado) return contacto ?? config["Agente:ContactoAyuda"] ?? ContactoPorDefecto; } }

    public async Task CargarAsync(MakotoDbContext db, CancellationToken ct = default)
    {
        var claves = new List<string> { ClaveActivo, ClaveNombre, ClaveMaxTurnos, ClaveContacto };
        var guardados = await db.Ajustes.AsNoTracking().Where(a => claves.Contains(a.Clave))
            .ToDictionaryAsync(a => a.Clave, a => a.Valor, ct);
        Aplicar(guardados);
    }

    public async Task GuardarAsync(MakotoDbContext db, bool activoNuevo, string nombreNuevo, int turnos, string contactoNuevo,
                                   CancellationToken ct = default)
    {
        var valores = new Dictionary<string, string>
        {
            [ClaveActivo] = activoNuevo ? "true" : "false",
            [ClaveNombre] = nombreNuevo,
            [ClaveMaxTurnos] = turnos.ToString(CultureInfo.InvariantCulture),
            [ClaveContacto] = contactoNuevo,
        };
        var claves = valores.Keys.ToList();
        var existentes = await db.Ajustes.Where(a => claves.Contains(a.Clave)).ToDictionaryAsync(a => a.Clave, ct);
        var ahora = DateTime.UtcNow;
        foreach (var (clave, valor) in valores)
        {
            if (!existentes.TryGetValue(clave, out var ajuste))
                db.Ajustes.Add(ajuste = new Ajuste { Clave = clave });
            ajuste.Valor = valor;
            ajuste.ActualizadoUtc = ahora;
        }
        await db.SaveChangesAsync(ct);
        Aplicar(valores);
    }

    private void Aplicar(IReadOnlyDictionary<string, string> v)
    {
        lock (candado)
        {
            if (v.TryGetValue(ClaveActivo, out var a) && bool.TryParse(a, out var b)) activo = b;
            if (v.TryGetValue(ClaveNombre, out var n) && !string.IsNullOrWhiteSpace(n)) nombre = n;
            if (v.TryGetValue(ClaveMaxTurnos, out var t) && int.TryParse(t, CultureInfo.InvariantCulture, out var x)) maxTurnos = x;
            if (v.TryGetValue(ClaveContacto, out var c) && !string.IsNullOrWhiteSpace(c)) contacto = c;
        }
    }
}
