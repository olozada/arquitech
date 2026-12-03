using Arquitectos.Application.Mpsi;
using Arquitectos.Domain.Mpsi;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Arquitectos.Tests;

public class MpsiFase3Tests
{
    private static IReadOnlyList<ProductAttributeDefinition> Definiciones() =>
        new ArquitectosDbContext(new DbContextOptionsBuilder<ArquitectosDbContext>()
            .UseSqlServer("Server=localhost;Database=Arquitectos;Trusted_Connection=True;TrustServerCertificate=True")
            .Options)
            .GetService<IDesignTimeModel>()!.Model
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

    [Fact]
    public void El_caracter桶_no_tumba_el_proceso_y_registra_NON_LATIN_CHAR()
    {
        var resultado = NormalizadorMpsi.Procesar("Estuco 桶 refuerzo 25 kg", "bulto", Definiciones());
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
        Assert.Contains(esperado.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture), unificado);
    }

    [Fact]
    public void Calibre_no_interpretable_queda_como_Unknown()
    {
        var resultado = NormalizadorMpsi.Procesar("Tornillo calibre Spiral cabeza hexagonal", "caja", Definiciones());
        Assert.Equal(SemillaMpsi.CategoriaFerreteria, resultado.CategoryId);
        var calibre = Assert.Single(resultado.Attributes, item => item.Codigo == "CALIBRE");
        Assert.True(calibre.IsUnknown);
    }

    [Fact]
    public void Una_referencia_sin_regla_de_categoria_queda_sin_clasificar()
    {
        var resultado = NormalizadorMpsi.Procesar("Pintura vinilo blanco 1 gal", "gl", Definiciones());
        Assert.Null(resultado.CategoryId);
        Assert.Equal(CategorySource.None, resultado.CategorySource);
    }

    [Fact]
    public void El_validador_PVC_presion_soldada_vs_roscada_permite_Variant_no_Exact()
    {
        var defs = Definiciones();
        var textoSoldada = NormalizadorMpsi.Procesar("Tubo pvc presion 1/2 soldable rde 11", "tubo", defs);
        var textoRoscada = NormalizadorMpsi.Procesar("Tubo pvc presion 1/2 roscable rde 11", "tubo", defs);
        Assert.Equal(SemillaMpsi.CategoriaPvcPresion, textoSoldada.CategoryId);
        Assert.Equal("soldada", Assert.Single(textoSoldada.Attributes, item => item.Codigo == "TIPO_UNION").ValueText);
        Assert.Equal("roscada", Assert.Single(textoRoscada.Attributes, item => item.Codigo == "TIPO_UNION").ValueText);
        var soldada = MappingRules.DesdeAtributosExtraidos(SemillaMpsi.CategoriaPvcPresion, textoSoldada.Attributes, defs);
        var roscada = MappingRules.DesdeAtributosExtraidos(SemillaMpsi.CategoriaPvcPresion, textoRoscada.Attributes, defs);
        var par = MappingRules.ValidatePairCompatibility(soldada, roscada);
        Assert.Equal(PairCompatibility.Variant, par.Compatibility);
        Assert.Equal(MappingType.Variant, par.TipoPermitido);
        var aprobacionExacta = MappingRules.ValidateMappingApproval(soldada, roscada, MappingType.Exact);
        Assert.False(aprobacionExacta.Aceptado);
        Assert.Equal(MappingRules.MappingTypeMismatch, aprobacionExacta.CodigoRechazo);
        var aprobacionVariante = MappingRules.ValidateMappingApproval(soldada, roscada, MappingType.Variant);
        Assert.True(aprobacionVariante.Aceptado);
    }

    [Fact]
    public void El_validador_con_no_critico_AllowsVariant_0_devuelve_NONCRITICAL_BLOCKING_DIFF()
    {
        var defs = Definiciones();
        var a = Lado(SemillaMpsi.CategoriaCemento, ("TIPO", "gris", true), ("CLASIFICACION", "estructural", true), ("RESISTENCIA", "42", false));
        var b = Lado(SemillaMpsi.CategoriaCemento, ("TIPO", "gris", true), ("CLASIFICACION", "estructural", true), ("RESISTENCIA", "47", false));
        Assert.Equal(PairCompatibility.Conflict, MappingRules.ValidatePairCompatibility(a, b).Compatibility);
        Assert.Equal(MappingRules.NoncriticalBlockingDiff, MappingRules.ValidatePairCompatibility(a, b).CodigoRechazo);
        Assert.Equal(MappingRules.NoncriticalBlockingDiff, MappingRules.ValidateMappingApproval(a, b, MappingType.Exact).CodigoRechazo);
        Assert.Equal(MappingRules.NoncriticalBlockingDiff, MappingRules.ValidateMappingApproval(b, a, MappingType.Variant).CodigoRechazo);
    }

    [Fact]
    public void Dos_referencias_con_no_critico_AllowsVariant_0_distinto_son_Conflict()
    {
        var defs = Definiciones();
        var a = MappingRules.DesdeAtributosExtraidos(
            SemillaMpsi.CategoriaCemento,
            [new AtributoExtraido("TIPO", AttributeRole.Identity, "gris", null, "gris", "t", 1, false),
                new AtributoExtraido("CLASIFICACION", AttributeRole.Identity, "estructural", null, "estructural", "c", 1, false),
                new AtributoExtraido("RESISTENCIA", AttributeRole.Identity, "42", null, "42", "r", 1, false)],
            defs);
        var b = MappingRules.DesdeAtributosExtraidos(
            SemillaMpsi.CategoriaCemento,
            [new AtributoExtraido("TIPO", AttributeRole.Identity, "gris", null, "gris", "t", 1, false),
                new AtributoExtraido("CLASIFICACION", AttributeRole.Identity, "estructural", null, "estructural", "c", 1, false),
                new AtributoExtraido("RESISTENCIA", AttributeRole.Identity, "47", null, "47", "r", 1, false)],
            defs);
        Assert.Equal(PairCompatibility.Conflict, MappingRules.ValidatePairCompatibility(a, b).Compatibility);
    }

    [Fact]
    public void ValidatePairCompatibility_y_ValidateMappingApproval_son_coherentes_con_la_tabla_de_5_14()
    {
        var defs = Definiciones();
        var referencia = MappingRules.DesdeAtributosExtraidos(
            SemillaMpsi.CategoriaPvcPresion,
            NormalizadorMpsi.Procesar("Tubo pvc presion 2\" soldable rde 11", "tubo", defs).Attributes,
            defs);
        var producto = MappingRules.DesdeAtributosExtraidos(
            SemillaMpsi.CategoriaPvcPresion,
            NormalizadorMpsi.Procesar("Tubo pvc presion 2\" soldable rde 11", "tubo", defs).Attributes,
            defs);
        var par = MappingRules.ValidatePairCompatibility(referencia, producto);
        Assert.Equal(PairCompatibility.Compatible, par.Compatibility);
        Assert.True(MappingRules.ValidateMappingApproval(referencia, producto, MappingType.Exact).Aceptado);
    }

    [Fact]
    public void El_GTIN_con_digito_de_control_invalido_queda_como_no_valido()
    {
        var gtin = IdentificadoresFuertesMpsi.NormalizarGtin("1234567890123", "gtin");
        Assert.False(gtin.IsValid);
    }

    [Fact]
    public void El_GTIN_igual_con_conflicto_critico_mantiene_Conflict_y_advierte_ID_ATTRIBUTE_CONTRADICTION()
    {
        var gtin = IdentificadoresFuertesMpsi.NormalizarGtin("036000291452", "gtin");
        Assert.True(gtin.IsValid);
        var defs = Definiciones();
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
        var normalizado = NormalizadorMpsi.Procesar("Cemento gris estructural UG x 50 kg", "bulto", defs);
        Assert.Contains(normalizado.Attributes, item => item.Codigo == "TIPO" && item.Role == AttributeRole.Identity);
        var persistidos = NormalizadorMpsi.AAtributosPersistidos(99, normalizado, defs, 1);
        Assert.Contains(persistidos, item => item.AttributeId > 0 && item.Source == AttributeSource.Extracted);
    }

    [Fact]
    public void El_validador_entre_hojas_distintas_devuelve_CATEGORY_MISMATCH()
    {
        var hojas = MappingRules.CandidatoEntreHojas(SemillaMpsi.CategoriaPvcPresion, SemillaMpsi.CategoriaPvcSanitario);
        Assert.False(hojas.Aceptado);
        Assert.Equal(MappingRules.CategoryMismatch, hojas.Codigo);
    }

    private static LadoHomologacion Lado(int categoria, params (string codigo, string valor, bool critico)[] atributos)
    {
        var defs = Definiciones().Where(item => item.CategoryId == categoria).ToDictionary(item => item.Code, StringComparer.OrdinalIgnoreCase);
        var lista = atributos.Select(item =>
        {
            var def = defs[item.codigo];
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
        return new LadoHomologacion(categoria, lista);
    }
}