using Arquitectos.Infrastructure.Almacenamiento;

namespace Arquitectos.Tests;

public sealed class RutasAlmacenamientoTests
{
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
    public void Los_archivos_nuevos_quedan_dentro_de_RutaBase()
    {
        var baseAlm = Path.Combine(Path.GetTempPath(), "arq-rutas-" + Guid.NewGuid().ToString("N"));
        var rutas = PruebasAlmacenamiento.Rutas(baseAlm);
        var ruta = rutas.NuevoArchivoAdjunto("soporte.jpg");

        Assert.StartsWith(Path.GetFullPath(baseAlm), Path.GetFullPath(ruta), StringComparison.OrdinalIgnoreCase);
    }
}