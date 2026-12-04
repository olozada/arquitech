using System.Text.Json;
using Arquitectos.Application.Actas;
using Arquitectos.Application.Movil;
using Arquitectos.Application.Presupuestos;
using Arquitectos.Infrastructure.Movil;
using FluentValidation;

namespace Arquitectos.Tests;

public sealed class ContratoMovilTests
{
    [Fact]
    public void La_solicitud_agregar_linea_v4_declara_el_esquema_nuevo()
    {
        var json = Leer("movil/v4/sincronizar-solicitud-agregar-linea.json");
        var solicitud = JsonSerializer.Deserialize<SincronizacionMovilSolicitud>(json, JsonPruebasApi.Movil)!;
        Assert.Equal(4, solicitud.VersionEsquema);
        var operacion = Assert.Single(solicitud.Operaciones);
        Assert.Equal("AgregarLinea", operacion.Tipo);
        Assert.Equal("El proveedor subió el precio", operacion.Linea!.JustificacionPrecio);
        Assert.True(operacion.Linea.NoPresupuestado);
        Assert.Equal("No estaba en el presupuesto", operacion.Linea.MotivoNoPresupuestado);
        Assert.True(new SincronizacionMovilValidador().Validate(solicitud).IsValid);
    }

    [Fact]
    public void La_solicitud_agregar_linea_v3_se_deserializa_y_valida()
    {
        var json = Leer("movil/v3/sincronizar-solicitud-agregar-linea.json");
        var solicitud = JsonSerializer.Deserialize<SincronizacionMovilSolicitud>(json, JsonPruebasApi.Movil)!;
        Assert.Equal(3, solicitud.VersionEsquema);
        Assert.Single(solicitud.Operaciones);
        Assert.Equal("AgregarLinea", solicitud.Operaciones[0].Tipo);
        Assert.Null(solicitud.Operaciones[0].Aprobado);
        var linea = solicitud.Operaciones[0].Linea;
        Assert.NotNull(linea);
        Assert.False(linea.NoPresupuestado);
        Assert.Null(linea.MotivoNoPresupuestado);

        Assert.False(new SincronizacionMovilValidador().Validate(solicitud).IsValid);
    }

    [Fact]
    public void La_respuesta_agregar_linea_v3_declara_aprobado_nulo()
    {
        var json = Leer("movil/v3/sincronizar-respuesta-agregar-linea-aplicada.json");
        var respuesta = JsonSerializer.Deserialize<SincronizacionMovilRespuesta>(json, JsonPruebasApi.Movil)!;
        var resultado = Assert.Single(respuesta.Resultados);
        Assert.Equal("Aplicada", resultado.Estado);
        Assert.Null(resultado.Aprobado);
        Assert.True(respuesta.RequiereNuevoPaquete);

        using var documento = JsonDocument.Parse(json);
        var resultadoJson = documento.RootElement.GetProperty("resultados")[0];
        Assert.True(
            resultadoJson.TryGetProperty("aprobado", out var aprobadoJson),
            "La respuesta debe incluir la propiedad aprobado.");
        Assert.Equal(JsonValueKind.Null, aprobadoJson.ValueKind);
        Assert.Null(resultado.Advertencias);
    }

    [Fact]
    public void La_respuesta_agregar_linea_v4_trae_advertencias_opcionales()
    {
        var json = Leer("movil/v4/sincronizar-respuesta-agregar-linea-aplicada.json");
        var respuesta = JsonSerializer.Deserialize<SincronizacionMovilRespuesta>(json, JsonPruebasApi.Movil)!;
        var aviso = Assert.Single(Assert.Single(respuesta.Resultados).Advertencias!);
        Assert.Equal("A3", aviso.Codigo);
        Assert.Equal(8, aviso.NumeroActaRelacionada);
        Assert.Equal(101, aviso.LineaId);
        Assert.Equal(3, aviso.ConstruccionId);
        Assert.Equal(5, aviso.ConceptoId);
        Assert.Contains("01/11/2026 a 09/11/2026", aviso.Mensaje);

        var sinLinea = JsonSerializer.Deserialize<AdvertenciaActaDto>(
            """{"codigo":"A3","mensaje":"x","numeroActaRelacionada":1,"lineaRelacionadaId":2}""",
            JsonPruebasApi.Movil)!;
        Assert.Null(sinLinea.LineaId);
        Assert.Equal(0, sinLinea.ConstruccionId);
        Assert.Equal(0, sinLinea.ConceptoId);
    }

    [Fact]
    public void La_solicitud_editar_linea_v3_se_deserializa_y_valida()
    {
        var json = Leer("movil/v3/sincronizar-solicitud-editar-linea.json");
        var solicitud = JsonSerializer.Deserialize<SincronizacionMovilSolicitud>(json, JsonPruebasApi.Movil)!;
        Assert.Equal(3, solicitud.VersionEsquema);
        var operacion = Assert.Single(solicitud.Operaciones);
        Assert.Equal("EditarLinea", operacion.Tipo);
        Assert.Equal(101, operacion.LineaId);
        Assert.NotNull(operacion.Linea);
        Assert.Equal("25.00", operacion.Linea!.Precio.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));

        Assert.False(new SincronizacionMovilValidador().Validate(solicitud).IsValid);
    }

    [Fact]
    public void La_respuesta_editar_linea_v3_declara_aprobado_nulo()
    {
        var json = Leer("movil/v3/sincronizar-respuesta-editar-linea-aplicada.json");
        var respuesta = JsonSerializer.Deserialize<SincronizacionMovilRespuesta>(json, JsonPruebasApi.Movil)!;
        var resultado = Assert.Single(respuesta.Resultados);
        Assert.Equal("Aplicada", resultado.Estado);
        Assert.Null(resultado.Aprobado);

        using var documento = JsonDocument.Parse(json);
        var resultadoJson = documento.RootElement.GetProperty("resultados")[0];
        Assert.Equal(JsonValueKind.Null, resultadoJson.GetProperty("aprobado").ValueKind);
    }

    [Fact]
    public void El_seguimiento_v4_trae_material_recibido_opcional()
    {
        var json = Leer("movil/v4/seguimiento-presupuesto.json");
        var seguimiento = JsonSerializer.Deserialize<SeguimientoDto>(json, JsonPruebasApi.Movil)!;
        Assert.Equal(70m, seguimiento.MaterialRecibido);
        Assert.Equal(40m, Assert.Single(seguimiento.Items).MaterialRecibido);
        Assert.Equal(30m, Assert.Single(seguimiento.RecibidoSinItem).MaterialRecibido);
        Assert.Equal(0m, seguimiento.Ejecutado);

        var viejo = JsonSerializer.Deserialize<SeguimientoDto>(
            """{"presupuestoId":1,"construccion":"Obra","resumen":{"subtotal":0,"totalMaterial":0,"totalManoObra":0,"imprevistos":0,"incremento":0,"administracion":0,"utilidad":0,"ivaUtilidad":0,"total":0},"ejecutado":8,"proyeccion":8,"noPresupuestado":0,"capitulos":[],"items":[],"noPresupuestados":[],"acumuladoMensual":[],"retirados":[]}""",
            JsonPruebasApi.Movil)!;
        Assert.Equal(0m, viejo.MaterialRecibido);
        Assert.Empty(viejo.RecibidoSinItem);
        Assert.Equal(8m, viejo.Ejecutado);
    }

    [Fact]
    public void El_esquema_v4_declara_obras_con_presupuesto()
    {
        var json = Leer("movil/v4/obras-con-presupuesto.json");
        using var documento = JsonDocument.Parse(json);
        var tabla = documento.RootElement.GetProperty("tabla").GetString();
        var columna = Assert.Single(documento.RootElement.GetProperty("columnas").EnumerateArray()).GetString();
        var esquema = EsquemaPaqueteMovil.Leer();

        Assert.Equal("obras_con_presupuesto", tabla);
        Assert.Equal("construccion_id", columna);
        Assert.Contains("CREATE TABLE obras_con_presupuesto (construccion_id INTEGER PRIMARY KEY);", esquema, StringComparison.Ordinal);
        Assert.Contains("version_esquema", esquema, StringComparison.Ordinal);
    }

    private static string Leer(string relativo) =>
        File.ReadAllText(RutaContrato(relativo));

    internal static string RutaContrato(string relativo)
    {
        var directorio = new DirectoryInfo(AppContext.BaseDirectory);
        while (directorio is not null && !File.Exists(Path.Combine(directorio.FullName, "backend", "Arquitectos.sln")))
        {
            directorio = directorio.Parent;
        }

        Assert.NotNull(directorio);
        return Path.Combine(directorio!.FullName, "contratos", relativo);
    }
}