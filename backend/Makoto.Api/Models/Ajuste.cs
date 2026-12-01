namespace Makoto.Api.Models;

/// <summary>
/// D-15: ajuste del sistema que el administrador cambia desde el panel sin volver a desplegar.
/// Hoy se usa para la URL de Voice Studio (el túnel de Colab cambia en cada sesión).
/// Nunca guarde aquí claves ni secretos: esos van solo en Render → Environment.
/// </summary>
public class Ajuste
{
    public string Clave { get; set; } = "";
    public string Valor { get; set; } = "";
    public DateTime ActualizadoUtc { get; set; }
}
