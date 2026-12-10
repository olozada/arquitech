namespace Arquitectos.Infrastructure.Movil;

internal static class OperacionMovilCampos
{
    public const int MaxTipo = 40;

    public const int MaxMensaje = 300;

    public static string? Recortar(string? valor, int maximo)
    {
        if (string.IsNullOrEmpty(valor))
        {
            return valor;
        }

        return valor.Length <= maximo ? valor : valor[..maximo];
    }
}