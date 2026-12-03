using System.Security.Cryptography;
using System.Text;

namespace Arquitectos.Application.Mpsi;

public sealed record HuellaReferencia(
    string DescriptionHash,
    string IdentityFingerprint,
    string ApprovalIdentityFingerprint,
    string VariantFingerprint,
    string PresentationFingerprint);

public enum EfectoReimportacion
{
    SoloPrecio,
    PresentacionCambiada,
    TextoCambiado,
    IdentidadCambiada,
    VarianteCambiada
}

public static class HuellasReferencia
{
    public static string DescripcionNormalizada(string descripcion)
    {
        var partes = descripcion.Trim().Split((char[])[' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', partes).ToUpperInvariant();
    }

    public static HuellaReferencia Calcular(
        string descripcion,
        int? categoriaId,
        string? unidad,
        bool unidadEsIdentidad,
        int versionNormalizacion)
    {
        var descripcionHash = Hash(DescripcionNormalizada(descripcion));
        var unidadTexto = unidad?.Trim().ToUpperInvariant() ?? "";
        var identidad = Hash($"{descripcionHash}|{unidadEsIdentidad}|{unidadTexto}|v{versionNormalizacion}");
        var aprobacion = Hash($"{categoriaId?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? ""}|{(unidadEsIdentidad ? unidadTexto : "")}");
        var variante = Hash("");
        var presentacion = Hash(unidadTexto);
        return new HuellaReferencia(descripcionHash, identidad, aprobacion, variante, presentacion);
    }

    public static EfectoReimportacion Decidir(HuellaReferencia anterior, HuellaReferencia nueva)
    {
        if (!Misma(anterior.ApprovalIdentityFingerprint, nueva.ApprovalIdentityFingerprint))
        {
            return EfectoReimportacion.IdentidadCambiada;
        }

        if (!Misma(anterior.VariantFingerprint, nueva.VariantFingerprint))
        {
            return EfectoReimportacion.VarianteCambiada;
        }

        if (!Misma(anterior.PresentationFingerprint, nueva.PresentationFingerprint))
        {
            return EfectoReimportacion.PresentacionCambiada;
        }

        if (!Misma(anterior.IdentityFingerprint, nueva.IdentityFingerprint))
        {
            return EfectoReimportacion.TextoCambiado;
        }

        return EfectoReimportacion.SoloPrecio;
    }

    public static string Hash(string texto)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(texto));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static bool Misma(string? izquierda, string? derecha) =>
        string.Equals(izquierda, derecha, StringComparison.Ordinal);
}
