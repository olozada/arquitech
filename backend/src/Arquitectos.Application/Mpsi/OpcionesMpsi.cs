namespace Arquitectos.Application.Mpsi;

public sealed class OpcionesMpsi
{
    public const string Seccion = "Mpsi";

    public string CarpetaImportaciones { get; set; } = "";

    public int LecturaSegundos { get; set; } = 60;

    public int LoteMinutos { get; set; } = 10;

    public bool Trabajador { get; set; }
}
