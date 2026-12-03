using System.Globalization;
using Arquitectos.Application.Mpsi;
using Arquitectos.Domain.Mpsi;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Arquitectos.Tests;

public class MpsiFase3Tests
{
    private static ArquitectosDbContext ContextoDiseno() =>
        new(new DbContextOptionsBuilder<ArquitectosDbContext>()
            .UseSqlServer("Server=localhost;Database=Arquitectos;Trusted_Connection=True;TrustServerCertificate=True")
            .Options);

    private static IReadOnlyList<ProductAttributeDefinition> Definiciones() =>
        ContextoDiseno().GetService<IDesignTimeModel>()!.Model
            .FindEntityType(typeof(ProductAttributeDefinition))!
            .GetSeedData()
            .Select(fila => new ProductAttributeDefinition
            {
                Id = (int)fila[nameof(ProductAttributeDefinition.Id)]!,
                CategoryId = (int)fila[nameof(ProductAttributeDefinition.CategoryId)]!,
                Code = (string)fila[nameof(ProductAttributeDefinition.Code)]!,
                Name = (string)fila[nameof(ProductAttributeDefinition.Name)]!,
                DataType = (AttributeDataType)fila[nameof(ProductAttributeDefinition.DataType)]!,
                Role = (AttributeRole)fila[nameof(ProductAttributeDefinition.Role)]!,
                IsCritical = (bool)fila[nameof(ProductAttributeDefinition.IsCritical)]!,
                MatchingWeight = (decimal)fila[nameof(ProductAttributeDefinition.MatchingWeight)]!,
                AllowsVariant = (bool)fila[nameof(ProductAttributeDefinition.AllowsVariant)]!,
                IsEconomicInput = (bool)fila[nameof(ProductAttributeDefinition.IsEconomicInput)]!,
                IsRequiredForApproval = (bool)fila[nameof(ProductAttributeDefinition.IsRequiredForApproval)]!,
                IsActive = (bool)fila[nameof(ProductAttributeDefinition.IsActive)]!
            })
            .ToList();

    private static IReadOnlyList<ProductCategory> Categorias() =>
        ContextoDiseno().GetService<IDesignTimeModel>()!.Model
            .FindEntityType(typeof(ProductCategory))!
            .GetSeedData()
            .Select(fila => new ProductCategory
            {
                Id = (int)fila[nameof(ProductCategory.Id)]!,
                ParentCategoryId = (int?)fila[nameof(ProductCategory.ParentCategoryId)],
                Name = (string)fila[nameof(ProductCategory.Name)]!,
                Code = (string)fila[nameof(ProductCategory.Code)]!
            })
            .ToList();

    private static ResultadoNormalizacion Procesar(string descripcion, string? unidad = null) =>
        NormalizadorMpsi.Procesar(descripcion, unidad, Definiciones(), Categorias());

    [Fact]
    public void La_fraccion_unicode_pegada_a_un_digito_queda_como_numero_mixto()
    {
        Assert.Equal("1 1/2", NormalizadorMpsi.TraducirSimbolosComunes("1½"));
        Assert.Equal("2 1/4", NormalizadorMpsi.TraducirSimbolosComunes("2¼"));
        Assert.Equal("1/2", NormalizadorMpsi.TraducirSimbolosComunes("½"));
    }

    [Fact]
    public void El_tubo_con_una_y_media_pulgada_unicode_extrae_DIAMETRO_1_5()
    {
        var resultado = Procesar("Tubo PVC presión 1½\" RDE 21", "tubo");
        Assert.Equal("1.5", Assert.Single(resultado.Attributes, item => item.Codigo == "DIAMETRO").ValueText);
    }

    [Fact]
    public void El_tubo_con_dos_y_media_pulgada_unicode_extrae_DIAMETRO_2_5()
    {
        var resultado = Procesar("Tubo PVC 2½\"", "tubo");
        Assert.Equal("2.5", Assert.Single(resultado.Attributes, item => item.Codigo == "DIAMETRO").ValueText);
    }

    [Fact]
    public void El_tubo_de_una_y_media_unicode_y_ascii_dan_el_mismo_DIAMETRO_y_son_Compatible()
    {
        var defs = Definiciones();
        var unicode = Procesar("Tubo PVC 1½\"", "tubo");
        var ascii = Procesar("Tubo PVC 1-1/2\"", "tubo");
        Assert.Equal(
            Assert.Single(unicode.Attributes, item => item.Codigo == "DIAMETRO").ValueText,
            Assert.Single(ascii.Attributes, item => item.Codigo == "DIAMETRO").ValueText);
        var unicodeRde = Procesar("Tubo PVC presión 1½\" RDE 21", "tubo");
        var asciiRde = Procesar("Tubo PVC presión 1-1/2\" RDE 21", "tubo");
        Assert.Equal(
            Assert.Single(unicodeRde.Attributes, item => item.Codigo == "DIAMETRO").ValueText,
            Assert.Single(asciiRde.Attributes, item => item.Codigo == "DIAMETRO").ValueText);
        var ladoUnicode = MappingRules.DesdeAtributosExtraidos(unicodeRde.CategoryId, unicodeRde.Attributes, defs);
        var ladoAscii = MappingRules.DesdeAtributosExtraidos(asciiRde.CategoryId, asciiRde.Attributes, defs);
        Assert.Equal(PairCompatibility.Compatible, MappingRules.ValidatePairCompatibility(ladoUnicode, ladoAscii).Compatibility);
    }

    [Fact]
    public void El_tubo_con_media_pulgada_unicode_extrae_DIAMETRO_sin_NON_LATIN_CHAR()
    {
        var resultado = Procesar("Tubo PVC presión ½\" RDE 21", "tubo");
        Assert.DoesNotContain(resultado.Avisos, aviso => aviso.Codigo == NormalizadorMpsi.NonLatinChar);
        Assert.Equal("0.5", Assert.Single(resultado.Attributes, item => item.Codigo == "DIAMETRO").ValueText);
    }

    [Fact]
    public void El_cemento_con_resistencia_kg_cm2_unicode_extrae_RESISTENCIA()
    {
        var resultado = Procesar("Cemento gris resistencia 280 kg/cm² x 50 kg", "bulto");
        Assert.DoesNotContain(resultado.Avisos, aviso => aviso.Codigo == NormalizadorMpsi.NonLatinChar);
        Assert.Equal("280", Assert.Single(resultado.Attributes, item => item.Codigo == "RESISTENCIA").ValueText);
    }

    [Fact]
    public void El_caracter桶_no_tumba_el_proceso_y_registra_NON_LATIN_CHAR()
    {
        var resultado = Procesar("Estuco 桶 refuerzo 25 kg", "bulto");
        Assert.Contains(resultado.Avisos, aviso => aviso.Codigo == NormalizadorMpsi.NonLatinChar);
        Assert.DoesNotContain("桶", resultado.SearchForm);
        Assert.Contains("estuco", resultado.SearchForm);
    }

    [Theory]
    [InlineData("1/2", 0.5)]
    [InlineData("1 1/2", 1.5)]
    [InlineData("1-1/2", 1.5)]
    public void La_normalizacion_interpreta_fracciones_en_pulgadas(string fraccion, decimal esperado)
    {
        Assert.True(MedidasMpsi.TryPulgadaDesdeFraccion(fraccion, out var valor));
        Assert.Equal(esperado, valor);
        var unificado = MedidasMpsi.UnificarFraccionPulgada($"tubo {fraccion}\"");
        Assert.Contains(esperado.ToString("0.####", CultureInfo.InvariantCulture), unificado);
    }

    [Fact]
    public void La_normalizacion_conserva_el_numero_en_medidas_de_longitud()
    {
        var resultado = Procesar("Varilla corrugada 12 m grado 420");
        Assert.Contains("12 m", resultado.SearchForm);
        Assert.DoesNotMatch(@"\b12\s+\s+m\b", resultado.SearchForm);
    }

    [Theory]
    [InlineData("Cemento gris estructural x 50 kg")]
    [InlineData("Cem gris x 50 kg")]
    public void El_cemento_con_peso_en_kg_no_extrae_RESISTENCIA(string descripcion)
    {
        var resultado = Procesar(descripcion, "bulto");
        Assert.DoesNotContain(resultado.Attributes, item => item.Codigo == "RESISTENCIA");
        Assert.Contains(resultado.Attributes, item => item.Codigo == "PESO_EMPAQUE_KG" && item.ValueDecimal == 50m);
    }

    [Fact]
    public void La_extraccion_de_cemento_distingue_gris_y_blanco_y_el_peso_del_empaque()
    {
        var gris = Procesar("CEMENTO GRIS Argos estructural resistencia 42,5 mpa x 50 kg", "bulto");
        var blanco = Procesar("Cemento blanco x 42,5 kg bulto", "bulto");
        Assert.Equal("gris", Assert.Single(gris.Attributes, item => item.Codigo == "TIPO").ValueText);
        Assert.Equal("blanco", Assert.Single(blanco.Attributes, item => item.Codigo == "TIPO").ValueText);
        Assert.Equal(50m, Assert.Single(gris.Attributes, item => item.Codigo == "PESO_EMPAQUE_KG").ValueDecimal);
        Assert.Equal(42.5m, Assert.Single(blanco.Attributes, item => item.Codigo == "PESO_EMPAQUE_KG").ValueDecimal);
        Assert.Equal("42.5", Assert.Single(gris.Attributes, item => item.Codigo == "RESISTENCIA").ValueText);
    }

    [Theory]
    [InlineData("Varilla corrugada 3/8\"", "0.375")]
    [InlineData("Varilla corrugada 1/2\" 6 m", "0.5")]
    [InlineData("Varilla No. 4 12 m", "0.5")]
    [InlineData("Varilla N°4 grado 60", "0.5")]
    [InlineData("Varilla N° 4 grado 60", "0.5")]
    [InlineData("Varilla #4 lisa", "0.5")]
    public void El_acero_convierte_fracciones_y_numero_de_varilla_a_DIAMETRO(string descripcion, string pulgadas)
    {
        var resultado = Procesar(descripcion, "barra");
        Assert.Equal(pulgadas, Assert.Single(resultado.Attributes, item => item.Codigo == "DIAMETRO").ValueText);
    }

    [Fact]
    public void El_alambron_en_mm_no_interpreta_numero_como_varilla()
    {
        var resultado = Procesar("Alambron 5.5 mm espesor", "rollo");
        Assert.DoesNotContain(resultado.Attributes, item => item.Codigo == "DIAMETRO");
    }

    [Fact]
    public void El_acero_mismo_DIAMETRO_con_1_2_y_No_4()
    {
        var media = Procesar("VAR corrug 1/2 pulg 6 m grado 60", "barra");
        var numero = Procesar("Varilla corrugada No 4 6 m grado 60", "barra");
        Assert.Equal(
            Assert.Single(media.Attributes, item => item.Codigo == "DIAMETRO").ValueText,
            Assert.Single(numero.Attributes, item => item.Codigo == "DIAMETRO").ValueText);
    }

    [Theory]
    [InlineData("Varilla corrugada 1/2\" 6 m grado 60", 6d, "60")]
    [InlineData("Varilla corrugada 1/2\" 12 m grado 420", 12d, "420")]
    public void El_acero_extrae_longitud_y_grado(string descripcion, double longitud, string grado)
    {
        var resultado = Procesar(descripcion, "barra");
        Assert.Equal((decimal)longitud, Assert.Single(resultado.Attributes, item => item.Codigo == "LONGITUD_BARRA_M").ValueDecimal);
        Assert.Equal(grado, Assert.Single(resultado.Attributes, item => item.Codigo == "GRADO").ValueText);
    }

    [Theory]
    [InlineData("Tubo pvc presion 1/2\" rde 11 soldable", SemillaMpsi.CategoriaPvcPresion, "11")]
    [InlineData("Tubo PVC sanitario 4\" rde 26 cepillado", SemillaMpsi.CategoriaPvcSanitario, "26")]
    [InlineData("Tubo conduit electrico 1\" rde 21", SemillaMpsi.CategoriaPvcConduit, "21")]
    public void El_PVC_por_familia_clasifica_y_extrae_RDE(string descripcion, int categoria, string rde)
    {
        var resultado = Procesar(descripcion, "tubo");
        Assert.Equal(categoria, resultado.CategoryId);
        Assert.Equal(rde, Assert.Single(resultado.Attributes, item => item.Codigo == "RDE_CLASE").ValueText);
    }

    [Fact]
    public void Los_tornillos_se_clasifican_en_ferreteria_aun_con_acero_y_extraen_medida_y_material()
    {
        var resultado = Procesar("Tornillo acero cabeza hexagonal 1/2\" x 50 und", "caja");
        Assert.Equal(SemillaMpsi.CategoriaFerreteria, resultado.CategoryId);
        Assert.Equal("tornillo", Assert.Single(resultado.Attributes, item => item.Codigo == "TIPO").ValueText);
        Assert.Equal("acero", Assert.Single(resultado.Attributes, item => item.Codigo == "MATERIAL").ValueText);
    }

    [Fact]
    public void Calibre_no_interpretable_queda_como_Unknown()
    {
        var resultado = Procesar("Tornillo acero calibre Spiral cabeza hexagonal", "caja");
        Assert.Equal(SemillaMpsi.CategoriaFerreteria, resultado.CategoryId);
        var calibre = Assert.Single(resultado.Attributes, item => item.Codigo == "CALIBRE");
        Assert.True(calibre.IsUnknown);
    }

    [Fact]
    public void La_normalizacion_aplica_tildes_abreviaturas_y_alias_de_unidad()
    {
        var resultado = Procesar("CEM gris estructural resistencia 42 mpa x 50 kg", "bto");
        Assert.Contains("cemento", resultado.SearchForm);
        Assert.Contains("50 kg", resultado.SearchForm);
        Assert.DoesNotMatch(@"\bcem\b", resultado.SearchForm);
    }

    [Fact]
    public void Una_referencia_sin_regla_de_categoria_queda_sin_clasificar()
    {
        var resultado = Procesar("Pintura vinilo blanco 1 gal", "gl");
        Assert.Null(resultado.CategoryId);
        Assert.Equal(CategorySource.None, resultado.CategorySource);
    }

    [Fact]
    public void El_validador_PVC_presion_soldada_vs_roscada_permite_Variant_no_Exact()
    {
        var defs = Definiciones();
        var textoSoldada = Procesar("Tubo pvc presion 1/2 soldable rde 11", "tubo");
        var textoRoscada = Procesar("Tubo pvc presion 1/2 roscable rde 11", "tubo");
        var soldada = MappingRules.DesdeAtributosExtraidos(SemillaMpsi.CategoriaPvcPresion, textoSoldada.Attributes, defs);
        var roscada = MappingRules.DesdeAtributosExtraidos(SemillaMpsi.CategoriaPvcPresion, textoRoscada.Attributes, defs);
        var par = MappingRules.ValidatePairCompatibility(soldada, roscada);
        Assert.Equal(PairCompatibility.Variant, par.Compatibility);
        var aprobacionExacta = MappingRules.ValidateMappingApproval(soldada, roscada, MappingType.Exact);
        Assert.False(aprobacionExacta.Aceptado);
        Assert.Equal(MappingRules.MappingTypeMismatch, aprobacionExacta.CodigoRechazo);
        Assert.True(MappingRules.ValidateMappingApproval(soldada, roscada, MappingType.Variant).Aceptado);
    }

    [Fact]
    public void El_validador_con_no_critico_AllowsVariant_0_devuelve_NONCRITICAL_BLOCKING_DIFF()
    {
        var a = Lado(SemillaMpsi.CategoriaCemento, ("TIPO", "gris", true), ("CLASIFICACION", "estructural", true), ("RESISTENCIA", "42", false));
        var b = Lado(SemillaMpsi.CategoriaCemento, ("TIPO", "gris", true), ("CLASIFICACION", "estructural", true), ("RESISTENCIA", "47", false));
        Assert.Equal(MappingRules.NoncriticalBlockingDiff, MappingRules.ValidatePairCompatibility(a, b).CodigoRechazo);
    }

    [Fact]
    public void Dos_referencias_con_no_critico_AllowsVariant_0_distinto_son_Conflict()
    {
        var defs = Definiciones();
        var a = LadoCompleto(SemillaMpsi.CategoriaCemento,
            ("TIPO", "gris"), ("CLASIFICACION", "estructural"), ("RESISTENCIA", "42"));
        var b = LadoCompleto(SemillaMpsi.CategoriaCemento,
            ("TIPO", "gris"), ("CLASIFICACION", "estructural"), ("RESISTENCIA", "47"));
        Assert.Equal(PairCompatibility.Conflict, MappingRules.ValidatePairCompatibility(a, b).Compatibility);
    }

    [Fact]
    public void ValidatePairCompatibility_y_ValidateMappingApproval_son_coherentes_con_la_tabla_de_5_14()
    {
        var defs = Definiciones();
        var attrs = Procesar("Tubo pvc presion 2\" soldable rde 11", "tubo").Attributes;
        var referencia = MappingRules.DesdeAtributosExtraidos(SemillaMpsi.CategoriaPvcPresion, attrs, defs);
        var producto = MappingRules.DesdeAtributosExtraidos(SemillaMpsi.CategoriaPvcPresion, attrs, defs);
        Assert.True(MappingRules.ValidateMappingApproval(referencia, producto, MappingType.Exact).Aceptado);
    }

    [Fact]
    public void El_cemento_gris_UG_50_kg_y_25_kg_son_Compatible_en_identidad()
    {
        var defs = Definiciones();
        var kg50 = MappingRules.DesdeAtributosExtraidos(SemillaMpsi.CategoriaCemento, Procesar("Cemento gris UG x 50 kg", "bulto").Attributes, defs);
        var kg25 = MappingRules.DesdeAtributosExtraidos(SemillaMpsi.CategoriaCemento, Procesar("Cemento gris UG x 25 kg", "bulto").Attributes, defs);
        Assert.Equal(PairCompatibility.Compatible, MappingRules.ValidatePairCompatibility(kg50, kg25).Compatibility);
        Assert.True(MappingRules.ValidateMappingApproval(kg50, kg25, MappingType.Exact).Aceptado);
    }

    [Fact]
    public void El_PVC_presion_misma_identidad_con_tubo_3_m_y_6_m_es_Compatible()
    {
        var defs = Definiciones();
        var tres = MappingRules.DesdeAtributosExtraidos(SemillaMpsi.CategoriaPvcPresion,
            Procesar("Tubo pvc presion 1/2\" soldable rde 11 3 m", "tubo").Attributes, defs);
        var seis = MappingRules.DesdeAtributosExtraidos(SemillaMpsi.CategoriaPvcPresion,
            Procesar("Tubo pvc presion 1/2\" soldable rde 11 6 m", "tubo").Attributes, defs);
        Assert.Equal(PairCompatibility.Compatible, MappingRules.ValidatePairCompatibility(tres, seis).Compatibility);
    }

    [Fact]
    public void El_atributo_de_presentacion_IsEconomicInput_no_participa_en_identidad()
    {
        var defs = Definiciones();
        var conPeso = Procesar("Cemento gris UG x 50 kg", "bulto");
        Assert.True(Assert.Single(conPeso.Attributes, item => item.Codigo == "PESO_EMPAQUE_KG").Role == AttributeRole.Presentation);
        var lado = MappingRules.DesdeAtributosExtraidos(SemillaMpsi.CategoriaCemento, conPeso.Attributes, defs);
        Assert.DoesNotContain(lado.Attributes, item => item.Code == "PESO_EMPAQUE_KG");
    }

    [Fact]
    public void El_critico_ausente_en_ambos_lados_bloquea_Exact()
    {
        var defs = Definiciones();
        var soloTipo = MappingRules.DesdeAtributosExtraidos(
            SemillaMpsi.CategoriaCemento,
            [new AtributoExtraido("TIPO", AttributeRole.Identity, "gris", null, "gris", "t", 1, false)],
            defs);
        var par = MappingRules.ValidatePairCompatibility(soloTipo, soloTipo);
        Assert.Equal(PairCompatibility.Unknown, par.Compatibility);
        Assert.Equal(MappingRules.CriticalUnknown, par.CodigoRechazo);
        Assert.False(MappingRules.ValidateMappingApproval(soloTipo, soloTipo, MappingType.Exact).Aceptado);
    }

    [Fact]
    public void El_GTIN_con_digito_de_control_invalido_queda_como_no_valido()
    {
        Assert.False(IdentificadoresFuertesMpsi.NormalizarGtin("1234567890123", "gtin").IsValid);
    }

    [Fact]
    public void El_GTIN_igual_con_conflicto_critico_mantiene_Conflict_y_advierte_ID_ATTRIBUTE_CONTRADICTION()
    {
        var gtin = IdentificadoresFuertesMpsi.NormalizarGtin("036000291452", "gtin");
        var a = Lado(SemillaMpsi.CategoriaCemento, ("TIPO", "gris", true), ("CLASIFICACION", "estructural", true));
        var b = Lado(SemillaMpsi.CategoriaCemento, ("TIPO", "blanco", true), ("CLASIFICACION", "estructural", true));
        var par = MappingRules.ValidatePairCompatibility(a, b, [gtin], [gtin]);
        Assert.Equal(PairCompatibility.Conflict, par.Compatibility);
        Assert.Equal(IdentificadoresFuertesMpsi.ContradiccionIdentificador, par.AdvertenciaIdentificador);
    }

    [Fact]
    public void El_MPN_con_marca_distinta_no_cuenta_como_identificador_fuerte()
    {
        var mpnA = IdentificadoresFuertesMpsi.NormalizarMpn("ABC-123", "MARCA_A", "mpn");
        var mpnB = IdentificadoresFuertesMpsi.NormalizarMpn("ABC-123", "MARCA_B", "mpn");
        Assert.False(IdentificadoresFuertesMpsi.CoincidenIdentificadoresFuertes([mpnA], [mpnB], out _));
    }

    [Fact]
    public void La_extraccion_deja_atributos_con_Role_en_SupplierProductAttribute()
    {
        var defs = Definiciones();
        var normalizado = Procesar("Cemento gris estructural UG x 50 kg", "bulto");
        var persistidos = NormalizadorMpsi.AAtributosPersistidos(99, normalizado, defs, 1);
        Assert.Contains(persistidos, item => item.AttributeId > 0 && item.Source == AttributeSource.Extracted);
    }

    [Fact]
    public void El_validador_entre_hojas_distintas_devuelve_CATEGORY_MISMATCH()
    {
        var hojas = MappingRules.CandidatoEntreHojas(SemillaMpsi.CategoriaPvcPresion, SemillaMpsi.CategoriaPvcSanitario);
        Assert.Equal(MappingRules.CategoryMismatch, hojas.Codigo);
    }

    private static LadoHomologacion Lado(int categoria, params (string codigo, string valor, bool critico)[] atributos)
    {
        var defs = Definiciones().Where(item => item.CategoryId == categoria).ToList();
        var mapa = defs.ToDictionary(item => item.Code, StringComparer.OrdinalIgnoreCase);
        var lista = atributos.Select(item =>
        {
            var def = mapa[item.codigo];
            return new ValorAtributoHomologacion(
                item.codigo,
                AttributeRole.Identity,
                def.IsCritical,
                def.AllowsVariant,
                def.MatchingWeight,
                item.valor,
                null,
                null,
                null,
                false);
        }).ToList();
        return new LadoHomologacion(categoria, lista, defs);
    }

    private static LadoHomologacion LadoCompleto(int categoria, params (string codigo, string valor)[] atributos)
    {
        var defs = Definiciones().Where(item => item.CategoryId == categoria).ToList();
        var mapa = defs.ToDictionary(item => item.Code, StringComparer.OrdinalIgnoreCase);
        var lista = atributos.Select(item =>
        {
            var def = mapa[item.codigo];
            return new ValorAtributoHomologacion(
                item.codigo,
                AttributeRole.Identity,
                def.IsCritical,
                def.AllowsVariant,
                def.MatchingWeight,
                item.valor,
                null,
                null,
                null,
                false);
        }).ToList();
        return new LadoHomologacion(categoria, lista, defs);
    }
}