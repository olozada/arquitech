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

    string NuevoArchivoAdjunto(string? nombreUsuario);
}