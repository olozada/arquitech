using Arquitectos.Infrastructure.Almacenamiento;

namespace Arquitectos.Tests;

public sealed class RutasAlmacenamientoTests
{
    [Fact]
    public void MpsiImportacion_no_guarda_ruta_de_disco_en_ImportBatch()
    {
        Assert.DoesNotContain(
            typeof(Arquitectos.Domain.Mpsi.ImportBatch).GetProperties().Select(propiedad => propiedad.Name),
            nombre => nombre.Contains("Path", StringComparison.OrdinalIgnoreCase) ||
                      nombre.Contains("Ruta", StringComparison.OrdinalIgnoreCase) ||
                      nombre.Contains("Disk", StringComparison.OrdinalIgnoreCase));
    }
    [Fact]
    public void Ruta_con_puntos_suspensivos_en_el_nombre_del_usuario_rechaza()
    {
        var rutas = PruebasAlmacenamiento.Rutas();

        Assert.Throws<InvalidOperationException>(() => rutas.NuevoArchivoAdjunto("../../../secreto.pdf"));
    }

    [Fact]
    public void Ruta_absoluta_del_usuario_fuera_de_la_base_no_se_acepta_al_leer()
    {
        var rutas = PruebasAlmacenamiento.Rutas();
        var fuera = Path.Combine(Path.GetTempPath(), "fuera-base-" + Guid.NewGuid().ToString("N") + ".pdf");

        Assert.False(rutas.PerteneceABase(fuera));
        Assert.Throws<InvalidOperationException>(() => rutas.VerificarDentroDeBase(fuera));
    }

    [Fact]
    public void ResolverLectura_RutaAbsolutaLegada_con_mpsi_import()
    {
        var baseAlm = Path.Combine(Path.GetTempPath(), "arq-rutas-mpsi-" + Guid.NewGuid().ToString("N"));
        var rutas = PruebasAlmacenamiento.Rutas(baseAlm);
        var carpeta = rutas.MpsiImportacionProveedor(3);
        var archivo = Path.Combine(carpeta, "abc.xlsx");
        File.WriteAllText(archivo, "x");

        var legada = $@"D:\sitio\api\datos\mpsi\import\3\abc.xlsx";
        Assert.True(rutas.TryResolverLectura(legada, out var resuelta));
        Assert.True(File.Exists(resuelta));
    }

    [Fact]
    public void Los_archivos_nuevos_quedan_dentro_de_RutaBase()
    {
        var baseAlm = Path.Combine(Path.GetTempPath(), "arq-rutas-" + Guid.NewGuid().ToString("N"));
        var rutas = PruebasAlmacenamiento.Rutas(baseAlm);
        var ruta = rutas.NuevoArchivoAdjunto("soporte.jpg");

        Assert.StartsWith(Path.GetFullPath(baseAlm), Path.GetFullPath(ruta), StringComparison.OrdinalIgnoreCase);
    }
}