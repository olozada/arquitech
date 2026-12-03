using System.Text.Json;
using Arquitectos.Api.Configuracion;
using Arquitectos.Application.Mpsi;
using Arquitectos.Domain.Entidades;
using Arquitectos.Domain.Mpsi;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Arquitectos.Tests;

public class CodigoOficialTests
{
    [Fact]
    public void El_primer_valor_de_la_secuencia_se_formatea_MAT_000001()
    {
        Assert.Equal("MAT-000001", CodigoOficial.Formatear(1));
        Assert.Equal("MAT-000042", CodigoOficial.Formatear(42));
    }

    [Fact]
    public void Un_valor_no_positivo_no_es_codigo_oficial()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CodigoOficial.Formatear(0));
    }
}

public class AuditoriaMpsiTests
{
    [Theory]
    [InlineData(OperacionMpsi.AprobarMapping, AccionAuditoria.Aprobar)]
    [InlineData(OperacionMpsi.RechazarMapping, AccionAuditoria.Rechazar)]
    [InlineData(OperacionMpsi.CrearProducto, AccionAuditoria.Crear)]
    [InlineData(OperacionMpsi.ActivarProducto, AccionAuditoria.Modificar)]
    [InlineData(OperacionMpsi.DeprecarProducto, AccionAuditoria.Modificar)]
    [InlineData(OperacionMpsi.CambioIdentidad, AccionAuditoria.Modificar)]
    [InlineData(OperacionMpsi.ImportacionForzada, AccionAuditoria.Importar)]
    [InlineData(OperacionMpsi.CambioConfigMatching, AccionAuditoria.Modificar)]
    [InlineData(OperacionMpsi.ReintentoManual, AccionAuditoria.Modificar)]
    public void Cada_operacion_de_5_19_guarda_operacion_y_correlation_id(string operacion, AccionAuditoria accion)
    {
        Assert.InRange(accion.ToString().Length, 1, 20);
        var json = AuditoriaMpsi.Cambios(operacion, "corr-" + operacion);
        using var documento = JsonDocument.Parse(json);
        Assert.Equal(operacion, documento.RootElement.GetProperty(AuditoriaMpsi.PropiedadOperacion).GetString());
        Assert.Equal("corr-" + operacion, documento.RootElement.GetProperty(AuditoriaMpsi.PropiedadCorrelationId).GetString());
        Assert.Equal(accion, AuditoriaMpsi.Accion(operacion));
    }
}

public class MpsiJsonTests
{
    [Fact]
    public void Los_enums_de_mpsi_salen_como_texto_y_los_demas_siguen_como_numero()
    {
        var opciones = new JsonSerializerOptions();
        MpsiJson.Registrar(opciones);

        Assert.Equal("\"Active\"", JsonSerializer.Serialize(ProductStatus.Active, opciones));
        Assert.Equal(((int)EstadoOrdenCompra.Recibida).ToString(), JsonSerializer.Serialize(EstadoOrdenCompra.Recibida, opciones));
    }
}

public class SemillaMpsiTests
{
    [Fact]
    public void La_semilla_trae_catalogo_proveedores_y_ningun_precio()
    {
        using var contexto = new ArquitectosDbContext(new DbContextOptionsBuilder<ArquitectosDbContext>()
            .UseSqlServer("Server=localhost;Database=Arquitectos;Trusted_Connection=True;TrustServerCertificate=True")
            .Options);
        var modelo = contexto.GetService<IDesignTimeModel>().Model;

        var categorias = modelo.FindEntityType(typeof(ProductCategory))!.GetSeedData().ToList();
        Assert.Contains(categorias, fila => Equals(fila[nameof(ProductCategory.Code)], "CEMENTO"));
        Assert.Contains(categorias, fila => Equals(fila[nameof(ProductCategory.Code)], "PVC_PRESION"));
        Assert.Equal(7, categorias.Count);

        var unidades = modelo.FindEntityType(typeof(UnitOfMeasure))!.GetSeedData().ToList();
        Assert.Contains(unidades, fila => Equals(fila[nameof(UnitOfMeasure.Code)], "UND"));
        Assert.Contains(unidades, fila => Equals(fila[nameof(UnitOfMeasure.Code)], "KG"));

        var alias = modelo.FindEntityType(typeof(UnitAlias))!.GetSeedData().ToList();
        Assert.Contains(alias, fila => Equals(fila[nameof(UnitAlias.Alias)], "bulto"));

        var conversiones = modelo.FindEntityType(typeof(UnitConversion))!.GetSeedData().ToList();
        Assert.Single(conversiones);
        Assert.Contains(conversiones, fila => Equals(fila[nameof(UnitConversion.Factor)], 1000m));
        Assert.Equal(ParesUnidad.Conversion, ParesUnidad.Estado("TON", "KG", [("TON", "KG")]));
        Assert.Equal(ParesUnidad.NoComparable, ParesUnidad.Estado("BULTO", "KG", [("TON", "KG")]));
        Assert.Equal(ParesUnidad.NoComparable, ParesUnidad.Estado("UND", "BARRA", [("TON", "KG")]));

        var estado = modelo.FindEntityType(typeof(CatalogState))!;
        Assert.True(estado.FindProperty(nameof(CatalogState.RowVersion))!.IsConcurrencyToken);
        Assert.Contains(estado.GetCheckConstraints(), restriccion => restriccion.Sql == "[Id] = 1");
        var corrida = modelo.FindEntityType(typeof(MatchRun))!;
        Assert.NotNull(corrida.FindProperty(nameof(MatchRun.ConfigVersion)));
        Assert.NotNull(corrida.FindProperty(nameof(MatchRun.NormalizationVersion)));

        var atributos = modelo.FindEntityType(typeof(ProductAttributeDefinition))!.GetSeedData().ToList();
        Assert.Contains(atributos, fila =>
            Equals(fila[nameof(ProductAttributeDefinition.CategoryId)], SemillaMpsi.CategoriaCemento)
            && Equals(fila[nameof(ProductAttributeDefinition.Code)], "TIPO")
            && Equals(fila[nameof(ProductAttributeDefinition.MatchingWeight)], 3m)
            && Equals(fila[nameof(ProductAttributeDefinition.IsCritical)], true));
        Assert.Contains(atributos, fila =>
            Equals(fila[nameof(ProductAttributeDefinition.CategoryId)], SemillaMpsi.CategoriaPvc)
            && Equals(fila[nameof(ProductAttributeDefinition.Code)], "TIPO_UNION")
            && Equals(fila[nameof(ProductAttributeDefinition.AllowsVariant)], true));
        Assert.DoesNotContain(atributos, fila =>
            Equals(fila[nameof(ProductAttributeDefinition.IsCritical)], true)
            && Equals(fila[nameof(ProductAttributeDefinition.AllowsVariant)], true));

        var proveedores = modelo.FindEntityType(typeof(Supplier))!.GetSeedData().ToList();
        Assert.Equal(["AND", "NOR", "OBR"], proveedores.Select(fila => (string)fila[nameof(Supplier.Code)]!).Order().ToArray());

        Assert.Empty(modelo.FindEntityType(typeof(ProductPrice))!.GetSeedData());
        var hojas = categorias.Select(fila => new ProductCategory
        {
            Id = (int)fila[nameof(ProductCategory.Id)]!,
            ParentCategoryId = (int?)fila[nameof(ProductCategory.ParentCategoryId)]
        }).ToList();
        Assert.False(MappingRules.EsHoja(SemillaMpsi.CategoriaPvc, hojas));
        MappingRules.ExigirHoja(SemillaMpsi.CategoriaPvcPresion, hojas);
        Assert.Throws<InvalidOperationException>(() => MappingRules.ExigirHoja(SemillaMpsi.CategoriaPvc, hojas));
        var cruce = MappingRules.CandidatoEntreHojas(SemillaMpsi.CategoriaPvcPresion, SemillaMpsi.CategoriaPvcSanitario);
        Assert.Equal(MappingRules.CategoryMismatch, cruce.Codigo);
        Assert.False(cruce.Equivalente);
        Assert.True(MappingRules.CandidatoEntreHojas(SemillaMpsi.CategoriaCemento, SemillaMpsi.CategoriaCemento).Equivalente);
        Assert.Empty(modelo.FindEntityType(typeof(Product))!.GetSeedData());

        var mapping = modelo.FindEntityType(typeof(ProductMapping))!;
        Assert.Contains(mapping.GetIndexes(), indice => indice.GetDatabaseName() == "IX_ProductMapping_Aprobado" && indice.IsUnique);
        var miembro = modelo.FindEntityType(typeof(MatchClusterMember))!;
        Assert.Contains(miembro.GetIndexes(), indice => indice.GetDatabaseName() == "IX_MatchClusterMember_Abierto" && indice.IsUnique);
    }
}
