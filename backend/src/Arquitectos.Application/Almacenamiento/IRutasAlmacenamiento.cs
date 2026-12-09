namespace Arquitectos.Application.Almacenamiento;

public interface IRutasAlmacenamiento
{
    string RutaBaseResuelta { get; }

    string Recepciones();

    string MpsiImportaciones();

    string MpsiImportacionProveedor(int proveedorId);

    string PaquetesMovil();

    bool PerteneceABase(string rutaAbsoluta);

    void VerificarDentroDeBase(string rutaAbsoluta);

    /// <summary>Ruta relativa a <see cref="RutaBaseResuelta"/> (por ejemplo <c>recepciones\abc.jpg</c>).</summary>
    string Relativa(string rutaAbsoluta);

    /// <summary>Resuelve una ruta relativa guardada bajo <see cref="RutaBaseResuelta"/>.</summary>
    string Absoluta(string rutaRelativa);

    /// <summary>Lectura compatible: relativas nuevas o absolutas legadas (extrae desde <c>recepciones\</c> o <c>mpsi\import\</c>).</summary>
    bool TryResolverLectura(string? valorGuardado, out string rutaAbsoluta);

    string NuevoArchivoAdjunto(string? nombreUsuario);
}