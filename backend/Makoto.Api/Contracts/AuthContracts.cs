using System.ComponentModel.DataAnnotations;

namespace Makoto.Api.Contracts;

// ── T2-20 · Login del administrador (pantalla A0) ──

public sealed record LoginRequest(
    [Required, StringLength(50, MinimumLength = 1)] string Usuario,
    [Required, StringLength(200, MinimumLength = 1)] string Contrasena);

/// <summary>Token para «Authorization: Bearer …» y cuándo vence (UTC).</summary>
public sealed record LoginResponse(string Token, DateTimeOffset ExpiraUtc, string Usuario, string Rol);

public sealed record SesionAdminResponse(string Usuario, string Rol, DateTimeOffset ExpiraUtc);
