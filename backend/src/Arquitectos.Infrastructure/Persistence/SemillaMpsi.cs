using Arquitectos.Domain.Mpsi;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Infrastructure.Persistence;

public static class SemillaMpsi
{
    public const int CategoriaCemento = 1;
    public const int CategoriaAcero = 2;
    public const int CategoriaPvc = 3;
    public const int CategoriaFerreteria = 4;
    public const int CategoriaPvcPresion = 5;
    public const int CategoriaPvcSanitario = 6;
    public const int CategoriaPvcConduit = 7;

    public const int UnidadUnd = 1;
    public const int UnidadBulto = 2;
    public const int UnidadBolsa = 3;
    public const int UnidadBarra = 4;
    public const int UnidadTubo = 5;
    public const int UnidadKg = 6;
    public const int UnidadMetro = 7;
    public const int UnidadGalon = 8;
    public const int UnidadRollo = 9;
    public const int UnidadCaja = 10;
    public const int UnidadTonelada = 11;

    public static readonly DateTime Fecha = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public static void Aplicar(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProductCategory>().HasData(
            Categoria(CategoriaCemento, null, "Cemento", "CEMENTO"),
            Categoria(CategoriaAcero, null, "Acero", "ACERO"),
            Categoria(CategoriaPvc, null, "PVC", "PVC"),
            Categoria(CategoriaFerreteria, null, "Ferretería", "FERRETERIA"),
            Categoria(CategoriaPvcPresion, CategoriaPvc, "Presión", "PVC_PRESION"),
            Categoria(CategoriaPvcSanitario, CategoriaPvc, "Sanitario", "PVC_SANITARIO"),
            Categoria(CategoriaPvcConduit, CategoriaPvc, "Conduit", "PVC_CONDUIT"));

        modelBuilder.Entity<UnitOfMeasure>().HasData(
            Unidad(UnidadUnd, "UND", "Unidad", UnitDimension.Count),
            Unidad(UnidadBulto, "BULTO", "Bulto", UnitDimension.Package),
            Unidad(UnidadBolsa, "BOLSA", "Bolsa", UnitDimension.Package),
            Unidad(UnidadBarra, "BARRA", "Barra", UnitDimension.Count),
            Unidad(UnidadTubo, "TUBO", "Tubo", UnitDimension.Count),
            Unidad(UnidadKg, "KG", "Kilogramo", UnitDimension.Mass),
            Unidad(UnidadMetro, "M", "Metro", UnitDimension.Length),
            Unidad(UnidadGalon, "GL", "Galón", UnitDimension.Volume),
            Unidad(UnidadRollo, "ROLLO", "Rollo", UnitDimension.Package),
            Unidad(UnidadCaja, "CAJA", "Caja", UnitDimension.Package),
            Unidad(UnidadTonelada, "TON", "Tonelada", UnitDimension.Mass));

        modelBuilder.Entity<UnitAlias>().HasData(
            Alias(1, "und", UnidadUnd),
            Alias(2, "un", UnidadUnd),
            Alias(3, "unid", UnidadUnd),
            Alias(4, "u", UnidadUnd),
            Alias(5, "bto", UnidadBulto),
            Alias(6, "bulto", UnidadBulto),
            Alias(7, "mt", UnidadMetro),
            Alias(8, "mts", UnidadMetro),
            Alias(9, "m", UnidadMetro),
            Alias(10, "kg", UnidadKg),
            Alias(11, "kgs", UnidadKg));

        modelBuilder.Entity<UnitConversion>().HasData(new UnitConversion
        {
            Id = 1,
            FromUnitId = UnidadTonelada,
            ToUnitId = UnidadKg,
            Factor = 1000m,
            IsActive = true
        });

        modelBuilder.Entity<CategoryAllowedDimension>().HasData(
            Dimension(CategoriaCemento, UnitDimension.Mass),
            Dimension(CategoriaCemento, UnitDimension.Package),
            Dimension(CategoriaAcero, UnitDimension.Mass),
            Dimension(CategoriaAcero, UnitDimension.Length),
            Dimension(CategoriaAcero, UnitDimension.Count),
            Dimension(CategoriaPvc, UnitDimension.Length),
            Dimension(CategoriaPvc, UnitDimension.Count),
            Dimension(CategoriaFerreteria, UnitDimension.Count),
            Dimension(CategoriaFerreteria, UnitDimension.Mass),
            Dimension(CategoriaFerreteria, UnitDimension.Package));

        modelBuilder.Entity<ProductAttributeDefinition>().HasData(Atributos());

        modelBuilder.Entity<Supplier>().HasData(
            Proveedor(1, "AND", "Proveedor simulado AND"),
            Proveedor(2, "NOR", "Proveedor simulado NOR"),
            Proveedor(3, "OBR", "Proveedor simulado OBR"));

        modelBuilder.Entity<CatalogState>().HasData(new CatalogState
        {
            Id = 1,
            ConfigVersion = 1,
            NormalizationVersion = 1
        });
    }

    private static ProductCategory Categoria(int id, int? padre, string nombre, string codigo) => new()
    {
        Id = id,
        ParentCategoryId = padre,
        Name = nombre,
        Code = codigo,
        UnitIsIdentity = false,
        IsActive = true
    };

    private static UnitOfMeasure Unidad(int id, string codigo, string nombre, UnitDimension dimension) => new()
    {
        Id = id,
        Code = codigo,
        Name = nombre,
        Dimension = dimension,
        IsActive = true
    };

    private static UnitAlias Alias(int id, string alias, int unidad) => new()
    {
        Id = id,
        Alias = alias,
        UnitId = unidad
    };

    private static CategoryAllowedDimension Dimension(int categoria, UnitDimension dimension) => new()
    {
        CategoryId = categoria,
        Dimension = dimension,
        IsActive = true
    };

    private static Supplier Proveedor(int id, string codigo, string nombre) => new()
    {
        Id = id,
        Code = codigo,
        Name = nombre,
        IsActive = true,
        CreatedAt = Fecha
    };

    private static ProductAttributeDefinition[] Atributos()
    {
        var filas = new List<ProductAttributeDefinition>();
        var id = 1;
        void Agregar(int categoria, string codigo, string nombre, AttributeDataType tipo, AttributeRole rol, bool critico, decimal peso, bool variante, bool economico, EconomicDimension? dimension, int? unidad)
        {
            filas.Add(new ProductAttributeDefinition
            {
                Id = id++,
                CategoryId = categoria,
                Code = codigo,
                Name = nombre,
                DataType = tipo,
                UnitId = unidad,
                Role = rol,
                IsCritical = critico,
                MatchingWeight = peso,
                AllowsVariant = variante,
                IsEconomicInput = economico,
                EconomicDimension = dimension,
                IsRequiredForApproval = critico,
                IsActive = true
            });
        }

        void Familia(int categoria, bool pvc)
        {
            if (!pvc && categoria == CategoriaCemento)
            {
                Agregar(categoria, "TIPO", "Tipo", AttributeDataType.Text, AttributeRole.Identity, true, 3, false, false, null, null);
                Agregar(categoria, "CLASIFICACION", "Clasificación", AttributeDataType.Text, AttributeRole.Identity, true, 3, false, false, null, null);
                Agregar(categoria, "RESISTENCIA", "Resistencia", AttributeDataType.Text, AttributeRole.Identity, false, 1, false, false, null, null);
                Agregar(categoria, "PESO_EMPAQUE_KG", "Peso del empaque", AttributeDataType.Decimal, AttributeRole.Presentation, false, 1, false, true, EconomicDimension.Mass, UnidadKg);
                return;
            }

            if (categoria == CategoriaAcero)
            {
                Agregar(categoria, "TIPO", "Tipo", AttributeDataType.Text, AttributeRole.Identity, true, 3, false, false, null, null);
                Agregar(categoria, "DIAMETRO", "Diámetro", AttributeDataType.Text, AttributeRole.Identity, true, 4, false, false, null, null);
                Agregar(categoria, "GRADO", "Grado", AttributeDataType.Text, AttributeRole.Identity, true, 2, false, false, null, null);
                Agregar(categoria, "LONGITUD_BARRA_M", "Longitud de barra", AttributeDataType.Decimal, AttributeRole.Presentation, false, 1, false, true, EconomicDimension.Length, UnidadMetro);
                Agregar(categoria, "PESO_ROLLO_KG", "Peso por rollo", AttributeDataType.Decimal, AttributeRole.Presentation, false, 1, false, true, EconomicDimension.Mass, UnidadKg);
                return;
            }

            if (pvc)
            {
                Agregar(categoria, "USO", "Uso", AttributeDataType.Text, AttributeRole.Identity, true, 4, false, false, null, null);
                Agregar(categoria, "DIAMETRO", "Diámetro", AttributeDataType.Text, AttributeRole.Identity, true, 4, false, false, null, null);
                Agregar(categoria, "RDE_CLASE", "RDE o clase", AttributeDataType.Text, AttributeRole.Identity, true, 3, false, false, null, null);
                Agregar(categoria, "TIPO_UNION", "Tipo de unión", AttributeDataType.Text, AttributeRole.Identity, false, 1, true, false, null, null);
                Agregar(categoria, "LONGITUD_TUBO_M", "Longitud de tubo", AttributeDataType.Decimal, AttributeRole.Presentation, false, 1, false, true, EconomicDimension.Length, UnidadMetro);
                return;
            }

            Agregar(categoria, "TIPO", "Tipo", AttributeDataType.Text, AttributeRole.Identity, true, 4, false, false, null, null);
            Agregar(categoria, "MEDIDA", "Medida", AttributeDataType.Text, AttributeRole.Identity, true, 4, false, false, null, null);
            Agregar(categoria, "MATERIAL", "Material", AttributeDataType.Text, AttributeRole.Identity, true, 2, false, false, null, null);
            Agregar(categoria, "CALIBRE", "Calibre", AttributeDataType.Text, AttributeRole.Identity, true, 2, false, false, null, null);
            Agregar(categoria, "ACABADO", "Acabado", AttributeDataType.Text, AttributeRole.Identity, false, 1, true, false, null, null);
            Agregar(categoria, "CANTIDAD_EMPAQUE", "Cantidad por empaque", AttributeDataType.Decimal, AttributeRole.Presentation, false, 1, false, true, EconomicDimension.Count, UnidadUnd);
            Agregar(categoria, "PESO_KG", "Peso", AttributeDataType.Decimal, AttributeRole.Presentation, false, 1, false, true, EconomicDimension.Mass, UnidadKg);
        }

        Familia(CategoriaCemento, false);
        Familia(CategoriaAcero, false);
        Familia(CategoriaPvc, true);
        Familia(CategoriaPvcPresion, true);
        Familia(CategoriaPvcSanitario, true);
        Familia(CategoriaPvcConduit, true);
        Familia(CategoriaFerreteria, false);
        return filas.ToArray();
    }
}
