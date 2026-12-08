using System.Security.Cryptography;
using System.Text;
using Makoto.Api.Data;
using Makoto.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Makoto.Api.Services;

/// <summary>D-22: con qué código entró una persona al estudio.</summary>
public enum TipoAcceso { Invalido, Estudio, Prueba }

/// <summary>
/// D-22 · Ajustes del estudio que el administrador cambia desde el panel sin volver a desplegar:
/// código de acceso de los participantes, código de las sesiones de prueba y meta de participantes.
///
/// · Valen en memoria (singleton): validar un código nunca consulta la base de datos.
/// · Se cargan de la tabla «ajustes» al arrancar (Program.cs) y se guardan ahí desde el panel.
/// · Si un ajuste nunca se guardó desde el panel, vale el de Render (Estudio__CodigoAcceso,
///   Estudio__CodigoPrueba, Estudio__MetaParticipantes).
/// Los códigos no son contraseñas (viajan en el enlace o el QR), por eso pueden vivir en la base.
/// </summary>
public sealed class AjustesEstudio(IConfiguration config)
{
    public const string ClaveCodigo = "estudio.codigo_acceso";
    public const string ClavePrueba = "estudio.codigo_prueba";
    public const string ClaveMeta = "estudio.meta_participantes";

    private readonly Lock candado = new();
    private string? codigoAcceso;
    private string? codigoPrueba;
    private int? meta;

    public string CodigoAcceso { get { lock (candado) return codigoAcceso ?? config["Estudio:CodigoAcceso"] ?? ""; } }
    public string CodigoPrueba { get { lock (candado) return codigoPrueba ?? config["Estudio:CodigoPrueba"] ?? ""; } }
    public int MetaParticipantes { get { lock (candado) return meta ?? config.GetValue("Estudio:MetaParticipantes", 0); } }
    /// <summary>true si los valores vigentes vienen del panel (tabla «ajustes») y no de Render.</summary>
    public bool DesdePanel { get { lock (candado) return codigoAcceso is not null || codigoPrueba is not null || meta is not null; } }

    /// <summary>
    /// Código de prueba → Prueba. Código del estudio → Estudio. Sin código del estudio configurado, cualquiera
    /// entra como Estudio (Program.cs lo advierte en el log). Comparación en tiempo constante.
    /// </summary>
    public TipoAcceso Validar(string? recibido)
    {
        var prueba = CodigoPrueba;
        var estudio = CodigoAcceso;
        if (!string.IsNullOrEmpty(prueba) && Iguales(prueba, recibido))
            return TipoAcceso.Prueba;
        if (string.IsNullOrEmpty(estudio))
            return TipoAcceso.Estudio;
        return Iguales(estudio, recibido) ? TipoAcceso.Estudio : TipoAcceso.Invalido;
    }

    private static bool Iguales(string esperado, string? recibido) =>
        recibido is not null &&
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(esperado), Encoding.UTF8.GetBytes(recibido));

    /// <summary>Lee los ajustes guardados desde el panel. Se llama una vez al arrancar.</summary>
    public async Task CargarAsync(MakotoDbContext db, CancellationToken ct = default)
    {
        var guardados = await db.Ajustes.AsNoTracking()
            .Where(a => a.Clave == ClaveCodigo || a.Clave == ClavePrueba || a.Clave == ClaveMeta)
            .ToDictionaryAsync(a => a.Clave, a => a.Valor, ct);
        Aplicar(guardados);
    }

    /// <summary>Guarda los tres ajustes en la base y los aplica de inmediato.</summary>
    public async Task GuardarAsync(MakotoDbContext db, string codigo, string prueba, int metaNueva, CancellationToken ct = default)
    {
        var valores = new Dictionary<string, string>
        {
            [ClaveCodigo] = codigo,
            [ClavePrueba] = prueba,
            [ClaveMeta] = metaNueva.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };
        var claves = valores.Keys.ToList();   // List.Contains se traduce a SQL sin ambigüedad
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

    private void Aplicar(IReadOnlyDictionary<string, string> valores)
    {
        lock (candado)
        {
            if (valores.TryGetValue(ClaveCodigo, out var c)) codigoAcceso = c;
            if (valores.TryGetValue(ClavePrueba, out var p)) codigoPrueba = p;
            if (valores.TryGetValue(ClaveMeta, out var m) && int.TryParse(m, out var n)) meta = n;
        }
    }
}
