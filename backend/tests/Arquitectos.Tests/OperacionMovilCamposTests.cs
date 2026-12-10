using Arquitectos.Infrastructure.Movil;

namespace Arquitectos.Tests;

public sealed class OperacionMovilCamposTests
{
    [Fact]
    public void Recortar_devuelve_null_o_vacio_sin_cambio()
    {
        Assert.Null(OperacionMovilCampos.Recortar(null, 300));
        Assert.Equal("", OperacionMovilCampos.Recortar("", 300));
    }

    [Fact]
    public void Recortar_limita_mensaje_a_300_y_tipo_a_40()
    {
        var mensaje = new string('a', 500);
        var tipo = new string('T', 50);
        Assert.Equal(300, OperacionMovilCampos.Recortar(mensaje, OperacionMovilCampos.MaxMensaje)!.Length);
        Assert.Equal(40, OperacionMovilCampos.Recortar(tipo, OperacionMovilCampos.MaxTipo)!.Length);
        Assert.Equal(new string('a', 300), OperacionMovilCampos.Recortar(mensaje, OperacionMovilCampos.MaxMensaje));
    }
}