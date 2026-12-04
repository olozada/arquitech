using Arquitectos.Application.Usuarios;

namespace Arquitectos.Application.Actas;

public sealed record ReferenciaPrecioDto(
    decimal? PrecioPresupuesto,
    decimal? PrecioMinimoLista,
    decimal? PrecioPromedioReciente,
    decimal? Referencia,
    decimal UmbralPct)
{
    public ReferenciaPrecioDto ParaPerfil(int tipoUsuarioId) =>
        tipoUsuarioId == PerfilesUsuario.Contratista
            ? this with { PrecioPresupuesto = null, PrecioMinimoLista = null, PrecioPromedioReciente = null }
            : this;
}
