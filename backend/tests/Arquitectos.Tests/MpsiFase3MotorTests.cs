using System.Text.Json;
using Arquitectos.Application.Mpsi;
using Arquitectos.Domain.Mpsi;
using Arquitectos.Infrastructure.Mpsi;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Tests;

public class MpsiFase3MotorTests
{
    private static readonly ConfiguracionMatching Configuracion = new();

    [Fact]
    public void TextScore_y_AttributeScore_reproducen_casos_fijos()
    {
        Assert.Equal(100m, PuntajeHomologacionMpsi.TextScore("tubo pvc presion", "tubo pvc presion", Configuracion));
        Assert.Equal(100m, PuntajeHomologacionMpsi.TextScore("pvc tubo", "tubo pvc", Configuracion));
        var iguales = Puntaje(Atributo("DIAMETRO", "0.5", 4, true), Atributo("DIAMETRO", "0.5", 4, true));
        Assert.Equal(100m, iguales.AttributeScore);
        var unLado = Puntaje(
            [Atributo("DIAMETRO", "0.5", 4, true), Atributo("RDE_CLASE", "21", 3, true)],
            [Atributo("DIAMETRO", "0.5", 4, true)]);
        Assert.Equal(100m, unLado.AttributeScore);
        Assert.Contains("RDE_CLASE", PuntajeHomologacionMpsi.ExplicacionJson(unLado.Explicacion));
    }

    [Fact]
    public void El_veto_por_Conflict_topa_el_score_en_74_y_Unknown_en_94()
    {
        var conflicto = Puntaje(Atributo("USO", "presion", 4, true), Atributo("USO", "sanitario", 4, true));
        Assert.Equal(CriticalCompatibility.Conflict, conflicto.Critico);
        Assert.True(conflicto.FinalScore <= 74m);
        var desconocido = Puntaje(
            [Atributo("USO", "presion", 4, true), Atributo("RDE_CLASE", "21", 3, true)],
            [Atributo("USO", "presion", 4, true)]);
        Assert.Equal(CriticalCompatibility.Unknown, desconocido.Critico);
        Assert.True(desconocido.FinalScore <= 94m);
    }

    [Fact]
    public void Sin_atributos_evaluables_el_denominador_cero_anula_AttributeScore()
    {
        var resultado = Puntaje([], []);
        Assert.Null(resultado.AttributeScore);
        Assert.Equal(CriticalCompatibility.Unknown, resultado.Critico);
        Assert.True(resultado.FinalScore <= 74m);
        Assert.Contains(PuntajeHomologacionMpsi.SinAtributosEvaluables, resultado.Explicacion.Reason);
    }

    [Fact]
    public void El_mismo_par_desde_ambos_lados_queda_en_una_fila_con_ambos_rankings()
    {
        var resultado = MotorHomologacionMpsi.Ejecutar(
            [Ref(1, 10, "tubo pvc"), Ref(2, 20, "tubo pvc")],
            [],
            []);
        var fila = Assert.Single(resultado.Candidatos);
        Assert.Equal(1, fila.OrigenId);
        Assert.Equal(2, fila.DestinoReferenciaId);
        Assert.Equal(1, fila.RangoOrigen);
        Assert.Equal(1, fila.RangoDestino);
    }

    [Fact]
    public void No_hay_autoreferencia_ni_pares_del_mismo_proveedor()
    {
        var resultado = MotorHomologacionMpsi.Ejecutar(
            [Ref(1, 10, "tubo"), Ref(2, 10, "tubo"), Ref(3, 20, "tubo")],
            [],
            []);
        Assert.DoesNotContain(resultado.Candidatos, item => item.OrigenId == item.DestinoReferenciaId);
        Assert.DoesNotContain(resultado.Candidatos, item => item.OrigenId == 1 && item.DestinoReferenciaId == 2);
        Assert.Contains(resultado.Candidatos, item => item.OrigenId == 1 && item.DestinoReferenciaId == 3);
    }

    [Fact]
    public void El_modo_B_compara_la_referencia_contra_el_producto()
    {
        var producto = new ProductoMatching(50, 5, "tubo pvc", "prod", Lado([Atributo("USO", "presion", 4, true)]));
        var resultado = MotorHomologacionMpsi.Ejecutar([Ref(1, 10, "tubo pvc")], [producto], []);
        var fila = Assert.Single(resultado.Candidatos);
        Assert.Equal(50, fila.DestinoProductoId);
        Assert.Null(fila.DestinoReferenciaId);
    }

    [Fact]
    public void A_aprox_B_y_B_aprox_C_no_une_a_A_y_C_si_son_Conflict()
    {
        var a = Ref(1, 10, "tubo pvc presion", [Atributo("USO", "presion", 4, true)]);
        var b = Ref(2, 20, "tubo pvc presion", [Atributo("USO", "presion", 4, true)]);
        var c = Ref(3, 30, "tubo pvc sanitario", [Atributo("USO", "sanitario", 4, true)]);
        var resultado = MotorHomologacionMpsi.Ejecutar([c, a, b], [], []);
        Assert.DoesNotContain(resultado.Clusteres, cluster => cluster.Miembros.Contains(1) && cluster.Miembros.Contains(3));
    }

    [Fact]
    public void El_ClusterCheck_evalua_A_C_fuera_del_top_N_sin_cambiar_la_bandeja()
    {
        var configuracion = Configuracion with { MaxAlmacenados = 1, MaxCandidatos = 1, UmbralRevision = 0 };
        var resultado = MotorHomologacionMpsi.Ejecutar(
            [
                Ref(1, 10, "xxxx xxxx"),
                Ref(2, 20, "xxxx xxxx yyyy"),
                Ref(3, 30, "yyyy yyyy")
            ],
            [],
            [],
            configuracion);
        var ac = resultado.Candidatos.Single(item => item.OrigenId == 1 && item.DestinoReferenciaId == 3);
        Assert.Equal(EvaluationReason.ClusterCheck, ac.Motivo);
        Assert.False(ac.VisibleOrigen);
        Assert.False(ac.VisibleDestino);
        var ab = resultado.Candidatos.Single(item => item.OrigenId == 1 && item.DestinoReferenciaId == 2);
        Assert.Equal(EvaluationReason.TopN, ab.Motivo);
        Assert.True(ab.VisibleOrigen);
        Assert.Contains(resultado.Clusteres, cluster => cluster.Miembros.OrderBy(item => item).SequenceEqual([1, 2, 3]));
    }

    [Fact]
    public void El_cluster_Single_tiene_MinPairScore_nulo()
    {
        var resultado = MotorHomologacionMpsi.Ejecutar([Ref(1, 10, "solo")], [], []);
        var cluster = Assert.Single(resultado.Clusteres);
        Assert.Equal(ClusterKind.Single, cluster.Tipo);
        Assert.Null(cluster.MinPairScore);
        Assert.Equal("[]", cluster.MatrizJson);
    }

    [Fact]
    public void El_consenso_no_infiere_Agreed_PartiallyUnknown_Varies_ni_Unknown()
    {
        var definiciones = new[]
        {
            Def("USO", true, false, 4),
            Def("ACABADO", false, true, 1)
        };
        var lados = new Dictionary<int, LadoHomologacion>
        {
            [1] = new(5, [Valor(definiciones[0], "presion"), Valor(definiciones[1], "zinc")], definiciones),
            [2] = new(5, [Valor(definiciones[0], "presion")], definiciones),
            [3] = new(5, [Valor(definiciones[0], "presion"), Valor(definiciones[1], "pavon")], definiciones)
        };
        var json = ConsensoAtributosMpsi.Proponer([1, 2], lados);
        Assert.Contains("PartiallyUnknown", json);
        Assert.Contains("Agreed", json);
        var varia = ConsensoAtributosMpsi.Proponer([1, 3], new Dictionary<int, LadoHomologacion> { [1] = lados[1], [3] = lados[3] });
        Assert.Contains("Varies", varia);
        var vacio = ConsensoAtributosMpsi.Proponer([2], new Dictionary<int, LadoHomologacion>
        {
            [2] = new(5, [], definiciones)
        });
        Assert.Contains("Unknown", vacio);
        Assert.DoesNotContain("infer", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void El_rechazo_en_modo_A_suprime_el_par_en_ambos_sentidos_salvo_cambio_de_huella()
    {
        var rechazo = new RechazoMatching(2, 1, null, "huella-a", "huella-b");
        var suprimido = MotorHomologacionMpsi.Ejecutar(
            [Ref(1, 10, "tubo", huella: "huella-a"), Ref(2, 20, "tubo", huella: "huella-b")],
            [],
            [rechazo]);
        Assert.Equal(CandidateStatus.Suppressed, Assert.Single(suprimido.Candidatos).Estado);
        var reconsiderado = MotorHomologacionMpsi.Ejecutar(
            [Ref(1, 10, "tubo", huella: "huella-nueva"), Ref(2, 20, "tubo", huella: "huella-b")],
            [],
            [rechazo]);
        Assert.Equal(CandidateStatus.Pending, Assert.Single(reconsiderado.Candidatos).Estado);
    }

    [Fact]
    public void La_referencia_sin_categoria_queda_fuera_del_matching()
    {
        var resultado = MotorHomologacionMpsi.Ejecutar(
            [Ref(1, 10, "tubo", categoria: null), Ref(2, 20, "tubo")],
            [],
            []);
        Assert.Empty(resultado.Candidatos);
        Assert.DoesNotContain(resultado.Clusteres, cluster => cluster.Miembros.Contains(1));
    }

    [Fact]
    public void El_mismo_conjunto_en_otro_orden_produce_los_mismos_clusters_y_rankings()
    {
        var a = Ref(1, 10, "alfa");
        var b = Ref(2, 20, "alfa");
        var c = Ref(3, 30, "beta");
        var uno = MotorHomologacionMpsi.Ejecutar([a, b, c], [], []);
        var dos = MotorHomologacionMpsi.Ejecutar([c, a, b], [], []);
        Assert.Equal(
            uno.Candidatos.Select(item => (item.OrigenId, item.DestinoReferenciaId, item.RangoOrigen, item.RangoDestino)),
            dos.Candidatos.Select(item => (item.OrigenId, item.DestinoReferenciaId, item.RangoOrigen, item.RangoDestino)));
        Assert.Equal(
            uno.Clusteres.Select(item => string.Join(',', item.Miembros.OrderBy(id => id))),
            dos.Clusteres.Select(item => string.Join(',', item.Miembros.OrderBy(id => id))));
    }

    [Fact]
    public void Los_empates_de_score_siguen_el_orden_de_4_3_1()
    {
        var resultado = MotorHomologacionMpsi.Ejecutar(
            [Ref(3, 30, "igual"), Ref(1, 10, "igual"), Ref(2, 20, "igual")],
            [],
            []);
        var primero = resultado.Candidatos.OrderBy(item => item.OrigenId).ThenBy(item => item.DestinoReferenciaId).First();
        Assert.Equal(1, primero.OrigenId);
        Assert.Equal(2, primero.DestinoReferenciaId);
    }

    [Fact]
    public async Task La_segunda_MatchRun_en_curso_falla_y_guarda_las_versiones()
    {
        using var conexion = new SqliteConnection("Data Source=:memory:");
        await conexion.OpenAsync();
        var opciones = new DbContextOptionsBuilder<ArquitectosDbContext>().UseSqlite(conexion).Options;
        using var contexto = new ArquitectosDbContext(opciones);
        contexto.Database.EnsureCreated();
        var servicio = new ImportacionMpsiServicio(contexto, new OpcionesMpsi());
        var id = await servicio.IniciarCorridaAsync(7, "lote", CancellationToken.None);
        var corrida = contexto.Set<MatchRun>().Single(item => item.Id == id);
        var estado = contexto.Set<CatalogState>().Single();
        Assert.Equal(estado.ConfigVersion, corrida.ConfigVersion);
        Assert.Equal(estado.NormalizationVersion, corrida.NormalizationVersion);
        Assert.Equal(JobType.MatchRun, contexto.Set<ProcessingJob>().Single().JobType);
        await Assert.ThrowsAsync<InvalidOperationException>(() => servicio.IniciarCorridaAsync(7, "lote", CancellationToken.None));
    }

    private static ResultadoPuntaje Puntaje(ValorAtributoHomologacion izquierda, ValorAtributoHomologacion derecha) =>
        Puntaje([izquierda], [derecha]);

    private static ResultadoPuntaje Puntaje(IReadOnlyList<ValorAtributoHomologacion> izquierda, IReadOnlyList<ValorAtributoHomologacion> derecha) =>
        PuntajeHomologacionMpsi.Calcular(Lado(izquierda), Lado(derecha), "tubo pvc", "tubo pvc", Configuracion, false, null);

    private static LadoHomologacion Lado(IReadOnlyList<ValorAtributoHomologacion> atributos)
    {
        var definiciones = atributos.Select((item, indice) => new ProductAttributeDefinition
        {
            Id = indice + 1,
            CategoryId = 5,
            Code = item.Code,
            Name = item.Code,
            Role = item.Role,
            IsCritical = item.IsCritical,
            MatchingWeight = item.MatchingWeight,
            AllowsVariant = item.AllowsVariant,
            IsActive = true
        }).ToList();
        return new LadoHomologacion(5, atributos, definiciones);
    }

    private static ValorAtributoHomologacion Atributo(string codigo, string valor, decimal peso, bool critico) =>
        new(codigo, AttributeRole.Identity, critico, false, peso, valor, null, null, null, false);

    private static ProductAttributeDefinition Def(string codigo, bool critico, bool variante, decimal peso) => new()
    {
        Id = codigo.Length,
        CategoryId = 5,
        Code = codigo,
        Name = codigo,
        Role = AttributeRole.Identity,
        IsCritical = critico,
        AllowsVariant = variante,
        MatchingWeight = peso,
        IsActive = true
    };

    private static ValorAtributoHomologacion Valor(ProductAttributeDefinition definicion, string valor) =>
        new(definicion.Code, definicion.Role, definicion.IsCritical, definicion.AllowsVariant, definicion.MatchingWeight, valor, null, null, null, false);

    private static ReferenciaMatching Ref(int id, int proveedor, string texto, IReadOnlyList<ValorAtributoHomologacion>? atributos = null, int? categoria = 5, string huella = "huella") =>
        new(id, proveedor, categoria, texto, huella, Lado(atributos ?? [Atributo("USO", "presion", 4, true)]), []);
}
