using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Arquitectos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MpsiPersistencia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "mpsi");

            migrationBuilder.CreateTable(
                name: "CatalogState",
                schema: "mpsi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ConfigVersion = table.Column<int>(type: "int", nullable: false),
                    NormalizationVersion = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogState", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MatchRun",
                schema: "mpsi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StartedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TriggeredBy = table.Column<int>(type: "int", nullable: false),
                    Scope = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ConfigVersion = table.Column<int>(type: "int", nullable: false),
                    NormalizationVersion = table.Column<int>(type: "int", nullable: false),
                    ThresholdsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    WeightsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MatchRun", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProcessingJob",
                schema: "mpsi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    JobType = table.Column<int>(type: "int", nullable: false),
                    TargetId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    MaxAttempts = table.Column<int>(type: "int", nullable: false, defaultValue: 3),
                    NextAttemptAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LockedBy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    LockedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LeaseExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastError = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProcessingJob", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProductCategory",
                schema: "mpsi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ParentCategoryId = table.Column<int>(type: "int", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    UnitIsIdentity = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductCategory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProductCategory_ProductCategory_ParentCategoryId",
                        column: x => x.ParentCategoryId,
                        principalSchema: "mpsi",
                        principalTable: "ProductCategory",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Supplier",
                schema: "mpsi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    TaxId = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Supplier", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UnitOfMeasure",
                schema: "mpsi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Dimension = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitOfMeasure", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CategoryAllowedDimension",
                schema: "mpsi",
                columns: table => new
                {
                    CategoryId = table.Column<int>(type: "int", nullable: false),
                    Dimension = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CategoryAllowedDimension", x => new { x.CategoryId, x.Dimension });
                    table.ForeignKey(
                        name: "FK_CategoryAllowedDimension_ProductCategory_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "mpsi",
                        principalTable: "ProductCategory",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ImportBatch",
                schema: "mpsi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupplierId = table.Column<int>(type: "int", nullable: false),
                    OriginalFileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    FileHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    SheetName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    HeaderRowNumber = table.Column<int>(type: "int", nullable: true),
                    ColumnMappingJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ImportedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ImportedBy = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    TotalRows = table.Column<int>(type: "int", nullable: false),
                    ValidRows = table.Column<int>(type: "int", nullable: false),
                    ErrorRows = table.Column<int>(type: "int", nullable: false),
                    DuplicateRows = table.Column<int>(type: "int", nullable: false),
                    SkippedRows = table.Column<int>(type: "int", nullable: false),
                    ErrorSummary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CorrelationId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ImportBatch", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ImportBatch_Supplier_SupplierId",
                        column: x => x.SupplierId,
                        principalSchema: "mpsi",
                        principalTable: "Supplier",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Product",
                schema: "mpsi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OfficialCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CategoryId = table.Column<int>(type: "int", nullable: false),
                    BaseUnitId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<int>(type: "int", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Product", x => x.Id);
                    table.CheckConstraint("CK_Product_Status", "[Status] IN (1, 2, 3, 4)");
                    table.ForeignKey(
                        name: "FK_Product_ProductCategory_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "mpsi",
                        principalTable: "ProductCategory",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Product_UnitOfMeasure_BaseUnitId",
                        column: x => x.BaseUnitId,
                        principalSchema: "mpsi",
                        principalTable: "UnitOfMeasure",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProductAttributeDefinition",
                schema: "mpsi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CategoryId = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    DataType = table.Column<int>(type: "int", nullable: false),
                    UnitId = table.Column<int>(type: "int", nullable: true),
                    Role = table.Column<int>(type: "int", nullable: false),
                    IsCritical = table.Column<bool>(type: "bit", nullable: false),
                    MatchingWeight = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 1m),
                    AllowsVariant = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    IsEconomicInput = table.Column<bool>(type: "bit", nullable: false),
                    EconomicDimension = table.Column<int>(type: "int", nullable: true),
                    IsRequiredForApproval = table.Column<bool>(type: "bit", nullable: false),
                    AllowedValuesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductAttributeDefinition", x => x.Id);
                    table.CheckConstraint("CK_ProductAttributeDefinition_Economico", "([IsEconomicInput] = 0 OR [EconomicDimension] IS NOT NULL)");
                    table.CheckConstraint("CK_ProductAttributeDefinition_Peso", "[MatchingWeight] > 0");
                    table.CheckConstraint("CK_ProductAttributeDefinition_Variante", "NOT ([IsCritical] = 1 AND [AllowsVariant] = 1)");
                    table.ForeignKey(
                        name: "FK_ProductAttributeDefinition_ProductCategory_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "mpsi",
                        principalTable: "ProductCategory",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProductAttributeDefinition_UnitOfMeasure_UnitId",
                        column: x => x.UnitId,
                        principalSchema: "mpsi",
                        principalTable: "UnitOfMeasure",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "SupplierProduct",
                schema: "mpsi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupplierId = table.Column<int>(type: "int", nullable: false),
                    SupplierCode = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    OriginalDescription = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    NormalizedDescription = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DescriptionHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    IdentityFingerprint = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ApprovalIdentityFingerprint = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    VariantFingerprint = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    PresentationFingerprint = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    CategoryId = table.Column<int>(type: "int", nullable: true),
                    CategorySource = table.Column<int>(type: "int", nullable: false),
                    CategoryRuleId = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    SupplierUnitId = table.Column<int>(type: "int", nullable: true),
                    IdentityStatus = table.Column<int>(type: "int", nullable: false),
                    NormalizationVersion = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierProduct", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierProduct_ProductCategory_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "mpsi",
                        principalTable: "ProductCategory",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SupplierProduct_Supplier_SupplierId",
                        column: x => x.SupplierId,
                        principalSchema: "mpsi",
                        principalTable: "Supplier",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SupplierProduct_UnitOfMeasure_SupplierUnitId",
                        column: x => x.SupplierUnitId,
                        principalSchema: "mpsi",
                        principalTable: "UnitOfMeasure",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "UnitAlias",
                schema: "mpsi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Alias = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    UnitId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitAlias", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UnitAlias_UnitOfMeasure_UnitId",
                        column: x => x.UnitId,
                        principalSchema: "mpsi",
                        principalTable: "UnitOfMeasure",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ImportRow",
                schema: "mpsi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ImportBatchId = table.Column<int>(type: "int", nullable: false),
                    RowNumber = table.Column<int>(type: "int", nullable: false),
                    RawCode = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    RawDescription = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RawUnit = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    RawPrice = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    RawPayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ImportRow", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ImportRow_ImportBatch_ImportBatchId",
                        column: x => x.ImportBatchId,
                        principalSchema: "mpsi",
                        principalTable: "ImportBatch",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "MatchCluster",
                schema: "mpsi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MatchRunId = table.Column<int>(type: "int", nullable: false),
                    CategoryId = table.Column<int>(type: "int", nullable: false),
                    ProposedName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ProposedAttributesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ClusterKind = table.Column<int>(type: "int", nullable: false),
                    MinPairScore = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true),
                    CompatibilityMatrixJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ResultProductId = table.Column<int>(type: "int", nullable: true),
                    ReviewedBy = table.Column<int>(type: "int", nullable: true),
                    ReviewedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MatchCluster", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MatchCluster_MatchRun_MatchRunId",
                        column: x => x.MatchRunId,
                        principalSchema: "mpsi",
                        principalTable: "MatchRun",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MatchCluster_ProductCategory_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "mpsi",
                        principalTable: "ProductCategory",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MatchCluster_Product_ResultProductId",
                        column: x => x.ResultProductId,
                        principalSchema: "mpsi",
                        principalTable: "Product",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProductRelationship",
                schema: "mpsi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProductId = table.Column<int>(type: "int", nullable: false),
                    RelatedProductId = table.Column<int>(type: "int", nullable: false),
                    RelationType = table.Column<int>(type: "int", nullable: false),
                    IsBidirectional = table.Column<bool>(type: "bit", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ApprovedBy = table.Column<int>(type: "int", nullable: false),
                    ApprovedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductRelationship", x => x.Id);
                    table.CheckConstraint("CK_ProductRelationship_Distintos", "[ProductId] <> [RelatedProductId]");
                    table.ForeignKey(
                        name: "FK_ProductRelationship_Product_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "mpsi",
                        principalTable: "Product",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProductRelationship_Product_RelatedProductId",
                        column: x => x.RelatedProductId,
                        principalSchema: "mpsi",
                        principalTable: "Product",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "UnitConversion",
                schema: "mpsi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FromUnitId = table.Column<int>(type: "int", nullable: false),
                    ToUnitId = table.Column<int>(type: "int", nullable: false),
                    Factor = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false),
                    CategoryId = table.Column<int>(type: "int", nullable: true),
                    ProductId = table.Column<int>(type: "int", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitConversion", x => x.Id);
                    table.CheckConstraint("CK_UnitConversion_Alcance", "NOT ([CategoryId] IS NOT NULL AND [ProductId] IS NOT NULL)");
                    table.CheckConstraint("CK_UnitConversion_Distintas", "[FromUnitId] <> [ToUnitId]");
                    table.CheckConstraint("CK_UnitConversion_Factor", "[Factor] > 0");
                    table.ForeignKey(
                        name: "FK_UnitConversion_ProductCategory_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "mpsi",
                        principalTable: "ProductCategory",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UnitConversion_Product_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "mpsi",
                        principalTable: "Product",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UnitConversion_UnitOfMeasure_FromUnitId",
                        column: x => x.FromUnitId,
                        principalSchema: "mpsi",
                        principalTable: "UnitOfMeasure",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UnitConversion_UnitOfMeasure_ToUnitId",
                        column: x => x.ToUnitId,
                        principalSchema: "mpsi",
                        principalTable: "UnitOfMeasure",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProductAttributeValue",
                schema: "mpsi",
                columns: table => new
                {
                    ProductId = table.Column<int>(type: "int", nullable: false),
                    AttributeId = table.Column<int>(type: "int", nullable: false),
                    ValueText = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ValueDecimal = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    ValueInteger = table.Column<int>(type: "int", nullable: true),
                    ValueBoolean = table.Column<bool>(type: "bit", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductAttributeValue", x => new { x.ProductId, x.AttributeId });
                    table.CheckConstraint("CK_ProductAttributeValue_UnValor", "(CASE WHEN [ValueText] IS NOT NULL THEN 1 ELSE 0 END + CASE WHEN [ValueDecimal] IS NOT NULL THEN 1 ELSE 0 END + CASE WHEN [ValueInteger] IS NOT NULL THEN 1 ELSE 0 END + CASE WHEN [ValueBoolean] IS NOT NULL THEN 1 ELSE 0 END) = 1");
                    table.ForeignKey(
                        name: "FK_ProductAttributeValue_ProductAttributeDefinition_AttributeId",
                        column: x => x.AttributeId,
                        principalSchema: "mpsi",
                        principalTable: "ProductAttributeDefinition",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProductAttributeValue_Product_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "mpsi",
                        principalTable: "Product",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "MatchRejection",
                schema: "mpsi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupplierProductId = table.Column<int>(type: "int", nullable: false),
                    TargetProductId = table.Column<int>(type: "int", nullable: true),
                    TargetSupplierProductId = table.Column<int>(type: "int", nullable: true),
                    SourceApprovalFingerprint = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    TargetApprovalFingerprint = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    NormalizationVersion = table.Column<int>(type: "int", nullable: false),
                    RejectedBy = table.Column<int>(type: "int", nullable: false),
                    RejectedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MatchRejection", x => x.Id);
                    table.CheckConstraint("CK_MatchRejection_ParCanonico", "[TargetSupplierProductId] IS NULL OR [SupplierProductId] < [TargetSupplierProductId]");
                    table.CheckConstraint("CK_MatchRejection_UnDestino", "([TargetProductId] IS NOT NULL AND [TargetSupplierProductId] IS NULL) OR ([TargetProductId] IS NULL AND [TargetSupplierProductId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_MatchRejection_Product_TargetProductId",
                        column: x => x.TargetProductId,
                        principalSchema: "mpsi",
                        principalTable: "Product",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MatchRejection_SupplierProduct_SupplierProductId",
                        column: x => x.SupplierProductId,
                        principalSchema: "mpsi",
                        principalTable: "SupplierProduct",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MatchRejection_SupplierProduct_TargetSupplierProductId",
                        column: x => x.TargetSupplierProductId,
                        principalSchema: "mpsi",
                        principalTable: "SupplierProduct",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProductMapping",
                schema: "mpsi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupplierProductId = table.Column<int>(type: "int", nullable: false),
                    ProductId = table.Column<int>(type: "int", nullable: false),
                    MappingStatus = table.Column<int>(type: "int", nullable: false),
                    MappingType = table.Column<int>(type: "int", nullable: false),
                    PresentationJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Score = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true),
                    SourceMatchCandidateId = table.Column<int>(type: "int", nullable: true),
                    DecisionSource = table.Column<int>(type: "int", nullable: false),
                    ApprovedBy = table.Column<int>(type: "int", nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductMapping", x => x.Id);
                    table.CheckConstraint("CK_ProductMapping_Aprobado", "([MappingStatus] <> 2 OR ([ApprovedBy] IS NOT NULL AND [ApprovedAt] IS NOT NULL AND [DecisionSource] = 1))");
                    table.CheckConstraint("CK_ProductMapping_Tipo", "[MappingType] IN (1, 2)");
                    table.ForeignKey(
                        name: "FK_ProductMapping_Product_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "mpsi",
                        principalTable: "Product",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProductMapping_SupplierProduct_SupplierProductId",
                        column: x => x.SupplierProductId,
                        principalSchema: "mpsi",
                        principalTable: "SupplierProduct",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "SupplierProductAttribute",
                schema: "mpsi",
                columns: table => new
                {
                    SupplierProductId = table.Column<int>(type: "int", nullable: false),
                    AttributeId = table.Column<int>(type: "int", nullable: false),
                    ValueText = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ValueDecimal = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    ValueInteger = table.Column<int>(type: "int", nullable: true),
                    ValueBoolean = table.Column<bool>(type: "bit", nullable: true),
                    RawFragment = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ExtractionRule = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    Confidence = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    IsUnknown = table.Column<bool>(type: "bit", nullable: false),
                    Source = table.Column<int>(type: "int", nullable: false),
                    SetBy = table.Column<int>(type: "int", nullable: true),
                    SetAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NormalizationVersion = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierProductAttribute", x => new { x.SupplierProductId, x.AttributeId });
                    table.CheckConstraint("CK_SupplierProductAttribute_Confianza", "[Confidence] >= 0 AND [Confidence] <= 1");
                    table.ForeignKey(
                        name: "FK_SupplierProductAttribute_ProductAttributeDefinition_AttributeId",
                        column: x => x.AttributeId,
                        principalSchema: "mpsi",
                        principalTable: "ProductAttributeDefinition",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SupplierProductAttribute_SupplierProduct_SupplierProductId",
                        column: x => x.SupplierProductId,
                        principalSchema: "mpsi",
                        principalTable: "SupplierProduct",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "SupplierProductHistory",
                schema: "mpsi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupplierProductId = table.Column<int>(type: "int", nullable: false),
                    OriginalDescription = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    DescriptionHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    IdentityFingerprint = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    PresentationFingerprint = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    SupplierUnitId = table.Column<int>(type: "int", nullable: true),
                    AttributesSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NormalizationVersion = table.Column<int>(type: "int", nullable: false),
                    ImportBatchId = table.Column<int>(type: "int", nullable: false),
                    ValidFrom = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ValidTo = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierProductHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierProductHistory_ImportBatch_ImportBatchId",
                        column: x => x.ImportBatchId,
                        principalSchema: "mpsi",
                        principalTable: "ImportBatch",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SupplierProductHistory_SupplierProduct_SupplierProductId",
                        column: x => x.SupplierProductId,
                        principalSchema: "mpsi",
                        principalTable: "SupplierProduct",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "SupplierProductIdentifier",
                schema: "mpsi",
                columns: table => new
                {
                    SupplierProductId = table.Column<int>(type: "int", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    Value = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Brand = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    SourceColumn = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    IsValid = table.Column<bool>(type: "bit", nullable: false),
                    ValidationMessage = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierProductIdentifier", x => new { x.SupplierProductId, x.Type });
                    table.ForeignKey(
                        name: "FK_SupplierProductIdentifier_SupplierProduct_SupplierProductId",
                        column: x => x.SupplierProductId,
                        principalSchema: "mpsi",
                        principalTable: "SupplierProduct",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ImportRowResult",
                schema: "mpsi",
                columns: table => new
                {
                    ImportRowId = table.Column<int>(type: "int", nullable: false),
                    ValidationStatus = table.Column<int>(type: "int", nullable: false),
                    ValidationMessage = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    OriginalParsedPrice = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    ParsedPrice = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    RequiredConfirmation = table.Column<bool>(type: "bit", nullable: false),
                    ConfirmationStatus = table.Column<int>(type: "int", nullable: false),
                    ConfirmedBy = table.Column<int>(type: "int", nullable: true),
                    ConfirmedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ConfirmationReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    UnitResolutionStatus = table.Column<int>(type: "int", nullable: false),
                    ResolvedUnitId = table.Column<int>(type: "int", nullable: true),
                    SupplierProductId = table.Column<int>(type: "int", nullable: true),
                    ProcessedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ImportRowResult", x => x.ImportRowId);
                    table.CheckConstraint("CK_ImportRowResult_Confirmacion", "(([RequiredConfirmation] = 1 AND [ConfirmationStatus] <> 1) OR ([RequiredConfirmation] = 0 AND [ConfirmationStatus] = 1))");
                    table.CheckConstraint("CK_ImportRowResult_Unidad", "(([ResolvedUnitId] IS NULL AND [UnitResolutionStatus] = 1) OR ([ResolvedUnitId] IS NOT NULL AND [UnitResolutionStatus] = 2))");
                    table.ForeignKey(
                        name: "FK_ImportRowResult_ImportRow_ImportRowId",
                        column: x => x.ImportRowId,
                        principalSchema: "mpsi",
                        principalTable: "ImportRow",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ImportRowResult_SupplierProduct_SupplierProductId",
                        column: x => x.SupplierProductId,
                        principalSchema: "mpsi",
                        principalTable: "SupplierProduct",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ImportRowResult_UnitOfMeasure_ResolvedUnitId",
                        column: x => x.ResolvedUnitId,
                        principalSchema: "mpsi",
                        principalTable: "UnitOfMeasure",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProductPrice",
                schema: "mpsi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupplierProductId = table.Column<int>(type: "int", nullable: false),
                    ImportBatchId = table.Column<int>(type: "int", nullable: false),
                    ImportRowId = table.Column<int>(type: "int", nullable: false),
                    RawUnitPrice = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    RawUnitText = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    SupplierUnitId = table.Column<int>(type: "int", nullable: true),
                    PriceConfirmationStatus = table.Column<int>(type: "int", nullable: false),
                    PackageQuantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    TaxIncluded = table.Column<bool>(type: "bit", nullable: true),
                    TaxRate = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    FreightAmount = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    FreightBasis = table.Column<int>(type: "int", nullable: true),
                    FreightReferenceQuantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    EffectiveDate = table.Column<DateTime>(type: "date", nullable: true),
                    CapturedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NormalizedUnitPrice = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    NormalizedUnitId = table.Column<int>(type: "int", nullable: true),
                    NetQuantity = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    PresentationFingerprint = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    NormalizationStatus = table.Column<int>(type: "int", nullable: false),
                    NormalizedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NormalizationVersion = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductPrice", x => x.Id);
                    table.CheckConstraint("CK_ProductPrice_Flete", "([FreightBasis] IS NULL AND [FreightAmount] IS NULL) OR ([FreightBasis] IS NOT NULL AND [FreightAmount] IS NOT NULL)");
                    table.CheckConstraint("CK_ProductPrice_FleteNoNegativo", "[FreightAmount] IS NULL OR [FreightAmount] >= 0");
                    table.CheckConstraint("CK_ProductPrice_FletePedido", "([FreightBasis] IS NULL OR [FreightBasis] <> 2 OR [FreightReferenceQuantity] > 0)");
                    table.CheckConstraint("CK_ProductPrice_Iva", "[TaxRate] IS NULL OR ([TaxRate] >= 0 AND [TaxRate] < 1)");
                    table.CheckConstraint("CK_ProductPrice_IvaIncluido", "[TaxIncluded] IS NULL OR [TaxIncluded] = 0 OR [TaxRate] IS NOT NULL");
                    table.CheckConstraint("CK_ProductPrice_UnidadPendiente", "(([SupplierUnitId] IS NULL AND [NormalizationStatus] = 4) OR ([SupplierUnitId] IS NOT NULL AND [NormalizationStatus] <> 4))");
                    table.ForeignKey(
                        name: "FK_ProductPrice_ImportBatch_ImportBatchId",
                        column: x => x.ImportBatchId,
                        principalSchema: "mpsi",
                        principalTable: "ImportBatch",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProductPrice_ImportRow_ImportRowId",
                        column: x => x.ImportRowId,
                        principalSchema: "mpsi",
                        principalTable: "ImportRow",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProductPrice_SupplierProduct_SupplierProductId",
                        column: x => x.SupplierProductId,
                        principalSchema: "mpsi",
                        principalTable: "SupplierProduct",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProductPrice_UnitOfMeasure_SupplierUnitId",
                        column: x => x.SupplierUnitId,
                        principalSchema: "mpsi",
                        principalTable: "UnitOfMeasure",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "MatchCandidate",
                schema: "mpsi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MatchRunId = table.Column<int>(type: "int", nullable: false),
                    SupplierProductId = table.Column<int>(type: "int", nullable: false),
                    CandidateProductId = table.Column<int>(type: "int", nullable: true),
                    CandidateSupplierProductId = table.Column<int>(type: "int", nullable: true),
                    MatchClusterId = table.Column<int>(type: "int", nullable: true),
                    RankFromSource = table.Column<int>(type: "int", nullable: false),
                    RankFromCandidate = table.Column<int>(type: "int", nullable: true),
                    TextScore = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    AttributeScore = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true),
                    FinalScore = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    CriticalCompatibility = table.Column<int>(type: "int", nullable: false),
                    PairCompatibility = table.Column<int>(type: "int", nullable: false),
                    SuggestedRelation = table.Column<int>(type: "int", nullable: false),
                    ConfidenceBand = table.Column<int>(type: "int", nullable: false),
                    ExplanationJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    EvaluationReason = table.Column<int>(type: "int", nullable: false),
                    InboxVisibleFromSource = table.Column<bool>(type: "bit", nullable: false),
                    InboxVisibleFromCandidate = table.Column<bool>(type: "bit", nullable: false),
                    GeneratedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MatchCandidate", x => x.Id);
                    table.CheckConstraint("CK_MatchCandidate_ParCanonico", "[CandidateSupplierProductId] IS NULL OR [CandidateSupplierProductId] > [SupplierProductId]");
                    table.CheckConstraint("CK_MatchCandidate_UnDestino", "([CandidateProductId] IS NOT NULL AND [CandidateSupplierProductId] IS NULL) OR ([CandidateProductId] IS NULL AND [CandidateSupplierProductId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_MatchCandidate_MatchCluster_MatchClusterId",
                        column: x => x.MatchClusterId,
                        principalSchema: "mpsi",
                        principalTable: "MatchCluster",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MatchCandidate_MatchRun_MatchRunId",
                        column: x => x.MatchRunId,
                        principalSchema: "mpsi",
                        principalTable: "MatchRun",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MatchCandidate_Product_CandidateProductId",
                        column: x => x.CandidateProductId,
                        principalSchema: "mpsi",
                        principalTable: "Product",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MatchCandidate_SupplierProduct_CandidateSupplierProductId",
                        column: x => x.CandidateSupplierProductId,
                        principalSchema: "mpsi",
                        principalTable: "SupplierProduct",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MatchCandidate_SupplierProduct_SupplierProductId",
                        column: x => x.SupplierProductId,
                        principalSchema: "mpsi",
                        principalTable: "SupplierProduct",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "MatchClusterMember",
                schema: "mpsi",
                columns: table => new
                {
                    MatchClusterId = table.Column<int>(type: "int", nullable: false),
                    SupplierProductId = table.Column<int>(type: "int", nullable: false),
                    SupplierId = table.Column<int>(type: "int", nullable: false),
                    MemberStatus = table.Column<int>(type: "int", nullable: false),
                    AlternativeClusterId = table.Column<int>(type: "int", nullable: true),
                    IsOpen = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MatchClusterMember", x => new { x.MatchClusterId, x.SupplierProductId });
                    table.ForeignKey(
                        name: "FK_MatchClusterMember_MatchCluster_AlternativeClusterId",
                        column: x => x.AlternativeClusterId,
                        principalSchema: "mpsi",
                        principalTable: "MatchCluster",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MatchClusterMember_MatchCluster_MatchClusterId",
                        column: x => x.MatchClusterId,
                        principalSchema: "mpsi",
                        principalTable: "MatchCluster",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MatchClusterMember_SupplierProduct_SupplierProductId",
                        column: x => x.SupplierProductId,
                        principalSchema: "mpsi",
                        principalTable: "SupplierProduct",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MatchClusterMember_Supplier_SupplierId",
                        column: x => x.SupplierId,
                        principalSchema: "mpsi",
                        principalTable: "Supplier",
                        principalColumn: "Id");
                });

            migrationBuilder.InsertData(
                schema: "mpsi",
                table: "CatalogState",
                columns: new[] { "Id", "ConfigVersion", "NormalizationVersion" },
                values: new object[] { 1, 1, 1 });

            migrationBuilder.InsertData(
                table: "MenuOpciones",
                columns: new[] { "Id", "Descripcion", "Icono", "Orden", "PadreId", "Url" },
                values: new object[] { 35, "MPSI", "package", 7, null, "/mpsi" });

            migrationBuilder.InsertData(
                schema: "mpsi",
                table: "ProductCategory",
                columns: new[] { "Id", "Code", "IsActive", "Name", "ParentCategoryId" },
                values: new object[,]
                {
                    { 1, "CEMENTO", true, "Cemento", null },
                    { 2, "ACERO", true, "Acero", null },
                    { 3, "PVC", true, "PVC", null },
                    { 4, "FERRETERIA", true, "Ferretería", null }
                });

            migrationBuilder.InsertData(
                schema: "mpsi",
                table: "Supplier",
                columns: new[] { "Id", "Code", "CreatedAt", "CreatedBy", "IsActive", "Name", "TaxId" },
                values: new object[,]
                {
                    { 1, "AND", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, true, "Proveedor simulado AND", null },
                    { 2, "NOR", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, true, "Proveedor simulado NOR", null },
                    { 3, "OBR", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, true, "Proveedor simulado OBR", null }
                });

            migrationBuilder.InsertData(
                schema: "mpsi",
                table: "UnitOfMeasure",
                columns: new[] { "Id", "Code", "Dimension", "IsActive", "Name" },
                values: new object[,]
                {
                    { 1, "UND", 1, true, "Unidad" },
                    { 2, "BULTO", 5, true, "Bulto" },
                    { 3, "BOLSA", 5, true, "Bolsa" },
                    { 4, "BARRA", 1, true, "Barra" },
                    { 5, "TUBO", 1, true, "Tubo" },
                    { 6, "KG", 2, true, "Kilogramo" },
                    { 7, "M", 3, true, "Metro" },
                    { 8, "GL", 4, true, "Galón" },
                    { 9, "ROLLO", 5, true, "Rollo" },
                    { 10, "CAJA", 5, true, "Caja" },
                    { 11, "TON", 2, true, "Tonelada" }
                });

            migrationBuilder.InsertData(
                schema: "mpsi",
                table: "CategoryAllowedDimension",
                columns: new[] { "CategoryId", "Dimension", "IsActive" },
                values: new object[,]
                {
                    { 1, 2, true },
                    { 1, 5, true },
                    { 2, 1, true },
                    { 2, 2, true },
                    { 2, 3, true },
                    { 3, 1, true },
                    { 3, 3, true },
                    { 4, 1, true },
                    { 4, 2, true },
                    { 4, 5, true }
                });

            migrationBuilder.InsertData(
                table: "MenuOpcionTipoUsuario",
                columns: new[] { "MenuOpcionId", "TipoUsuarioId" },
                values: new object[] { 35, 1 });

            migrationBuilder.InsertData(
                table: "MenuOpciones",
                columns: new[] { "Id", "Descripcion", "Icono", "Orden", "PadreId", "Url" },
                values: new object[,]
                {
                    { 36, "Importaciones", "file-up", 1, 35, "/mpsi/importaciones" },
                    { 37, "Homologación", "clipboard-check", 2, 35, "/mpsi/homologacion" },
                    { 38, "Catálogo", "ruler", 3, 35, "/mpsi/catalogo" },
                    { 39, "Precios", "tags", 4, 35, "/mpsi/precios" }
                });

            migrationBuilder.InsertData(
                schema: "mpsi",
                table: "ProductAttributeDefinition",
                columns: new[] { "Id", "AllowedValuesJson", "CategoryId", "Code", "DataType", "EconomicDimension", "IsActive", "IsCritical", "IsEconomicInput", "IsRequiredForApproval", "MatchingWeight", "Name", "Role", "UnitId" },
                values: new object[,]
                {
                    { 1, null, 1, "TIPO", 1, null, true, true, false, true, 3m, "Tipo", 1, null },
                    { 2, null, 1, "CLASIFICACION", 1, null, true, true, false, true, 3m, "Clasificación", 1, null },
                    { 3, null, 1, "RESISTENCIA", 1, null, true, false, false, false, 1m, "Resistencia", 1, null },
                    { 4, null, 1, "PESO_EMPAQUE_KG", 2, 1, true, false, true, false, 1m, "Peso del empaque", 2, 6 },
                    { 5, null, 2, "TIPO", 1, null, true, true, false, true, 3m, "Tipo", 1, null },
                    { 6, null, 2, "DIAMETRO", 1, null, true, true, false, true, 4m, "Diámetro", 1, null },
                    { 7, null, 2, "GRADO", 1, null, true, true, false, true, 2m, "Grado", 1, null },
                    { 8, null, 2, "LONGITUD_BARRA_M", 2, 2, true, false, true, false, 1m, "Longitud de barra", 2, 7 },
                    { 9, null, 2, "PESO_ROLLO_KG", 2, 1, true, false, true, false, 1m, "Peso por rollo", 2, 6 },
                    { 10, null, 3, "USO", 1, null, true, true, false, true, 4m, "Uso", 1, null },
                    { 11, null, 3, "DIAMETRO", 1, null, true, true, false, true, 4m, "Diámetro", 1, null },
                    { 12, null, 3, "RDE_CLASE", 1, null, true, true, false, true, 3m, "RDE o clase", 1, null }
                });

            migrationBuilder.InsertData(
                schema: "mpsi",
                table: "ProductAttributeDefinition",
                columns: new[] { "Id", "AllowedValuesJson", "AllowsVariant", "CategoryId", "Code", "DataType", "EconomicDimension", "IsActive", "IsCritical", "IsEconomicInput", "IsRequiredForApproval", "MatchingWeight", "Name", "Role", "UnitId" },
                values: new object[] { 13, null, true, 3, "TIPO_UNION", 1, null, true, false, false, false, 1m, "Tipo de unión", 1, null });

            migrationBuilder.InsertData(
                schema: "mpsi",
                table: "ProductAttributeDefinition",
                columns: new[] { "Id", "AllowedValuesJson", "CategoryId", "Code", "DataType", "EconomicDimension", "IsActive", "IsCritical", "IsEconomicInput", "IsRequiredForApproval", "MatchingWeight", "Name", "Role", "UnitId" },
                values: new object[,]
                {
                    { 14, null, 3, "LONGITUD_TUBO_M", 2, 2, true, false, true, false, 1m, "Longitud de tubo", 2, 7 },
                    { 30, null, 4, "TIPO", 1, null, true, true, false, true, 4m, "Tipo", 1, null },
                    { 31, null, 4, "MEDIDA", 1, null, true, true, false, true, 4m, "Medida", 1, null },
                    { 32, null, 4, "MATERIAL", 1, null, true, true, false, true, 2m, "Material", 1, null },
                    { 33, null, 4, "CALIBRE", 1, null, true, true, false, true, 2m, "Calibre", 1, null }
                });

            migrationBuilder.InsertData(
                schema: "mpsi",
                table: "ProductAttributeDefinition",
                columns: new[] { "Id", "AllowedValuesJson", "AllowsVariant", "CategoryId", "Code", "DataType", "EconomicDimension", "IsActive", "IsCritical", "IsEconomicInput", "IsRequiredForApproval", "MatchingWeight", "Name", "Role", "UnitId" },
                values: new object[] { 34, null, true, 4, "ACABADO", 1, null, true, false, false, false, 1m, "Acabado", 1, null });

            migrationBuilder.InsertData(
                schema: "mpsi",
                table: "ProductAttributeDefinition",
                columns: new[] { "Id", "AllowedValuesJson", "CategoryId", "Code", "DataType", "EconomicDimension", "IsActive", "IsCritical", "IsEconomicInput", "IsRequiredForApproval", "MatchingWeight", "Name", "Role", "UnitId" },
                values: new object[,]
                {
                    { 35, null, 4, "CANTIDAD_EMPAQUE", 2, 4, true, false, true, false, 1m, "Cantidad por empaque", 2, 1 },
                    { 36, null, 4, "PESO_KG", 2, 1, true, false, true, false, 1m, "Peso", 2, 6 }
                });

            migrationBuilder.InsertData(
                schema: "mpsi",
                table: "ProductCategory",
                columns: new[] { "Id", "Code", "IsActive", "Name", "ParentCategoryId" },
                values: new object[,]
                {
                    { 5, "PVC_PRESION", true, "Presión", 3 },
                    { 6, "PVC_SANITARIO", true, "Sanitario", 3 },
                    { 7, "PVC_CONDUIT", true, "Conduit", 3 }
                });

            migrationBuilder.InsertData(
                schema: "mpsi",
                table: "UnitAlias",
                columns: new[] { "Id", "Alias", "UnitId" },
                values: new object[,]
                {
                    { 1, "und", 1 },
                    { 2, "un", 1 },
                    { 3, "unid", 1 },
                    { 4, "u", 1 },
                    { 5, "bto", 2 },
                    { 6, "bulto", 2 },
                    { 7, "mt", 7 },
                    { 8, "mts", 7 },
                    { 9, "m", 7 },
                    { 10, "kg", 6 },
                    { 11, "kgs", 6 }
                });

            migrationBuilder.InsertData(
                schema: "mpsi",
                table: "UnitConversion",
                columns: new[] { "Id", "CategoryId", "Factor", "FromUnitId", "IsActive", "ProductId", "ToUnitId" },
                values: new object[] { 1, null, 1000m, 11, true, null, 6 });

            migrationBuilder.InsertData(
                table: "MenuOpcionTipoUsuario",
                columns: new[] { "MenuOpcionId", "TipoUsuarioId" },
                values: new object[,]
                {
                    { 36, 1 },
                    { 37, 1 },
                    { 38, 1 },
                    { 39, 1 }
                });

            migrationBuilder.InsertData(
                schema: "mpsi",
                table: "ProductAttributeDefinition",
                columns: new[] { "Id", "AllowedValuesJson", "CategoryId", "Code", "DataType", "EconomicDimension", "IsActive", "IsCritical", "IsEconomicInput", "IsRequiredForApproval", "MatchingWeight", "Name", "Role", "UnitId" },
                values: new object[,]
                {
                    { 15, null, 5, "USO", 1, null, true, true, false, true, 4m, "Uso", 1, null },
                    { 16, null, 5, "DIAMETRO", 1, null, true, true, false, true, 4m, "Diámetro", 1, null },
                    { 17, null, 5, "RDE_CLASE", 1, null, true, true, false, true, 3m, "RDE o clase", 1, null }
                });

            migrationBuilder.InsertData(
                schema: "mpsi",
                table: "ProductAttributeDefinition",
                columns: new[] { "Id", "AllowedValuesJson", "AllowsVariant", "CategoryId", "Code", "DataType", "EconomicDimension", "IsActive", "IsCritical", "IsEconomicInput", "IsRequiredForApproval", "MatchingWeight", "Name", "Role", "UnitId" },
                values: new object[] { 18, null, true, 5, "TIPO_UNION", 1, null, true, false, false, false, 1m, "Tipo de unión", 1, null });

            migrationBuilder.InsertData(
                schema: "mpsi",
                table: "ProductAttributeDefinition",
                columns: new[] { "Id", "AllowedValuesJson", "CategoryId", "Code", "DataType", "EconomicDimension", "IsActive", "IsCritical", "IsEconomicInput", "IsRequiredForApproval", "MatchingWeight", "Name", "Role", "UnitId" },
                values: new object[,]
                {
                    { 19, null, 5, "LONGITUD_TUBO_M", 2, 2, true, false, true, false, 1m, "Longitud de tubo", 2, 7 },
                    { 20, null, 6, "USO", 1, null, true, true, false, true, 4m, "Uso", 1, null },
                    { 21, null, 6, "DIAMETRO", 1, null, true, true, false, true, 4m, "Diámetro", 1, null },
                    { 22, null, 6, "RDE_CLASE", 1, null, true, true, false, true, 3m, "RDE o clase", 1, null }
                });

            migrationBuilder.InsertData(
                schema: "mpsi",
                table: "ProductAttributeDefinition",
                columns: new[] { "Id", "AllowedValuesJson", "AllowsVariant", "CategoryId", "Code", "DataType", "EconomicDimension", "IsActive", "IsCritical", "IsEconomicInput", "IsRequiredForApproval", "MatchingWeight", "Name", "Role", "UnitId" },
                values: new object[] { 23, null, true, 6, "TIPO_UNION", 1, null, true, false, false, false, 1m, "Tipo de unión", 1, null });

            migrationBuilder.InsertData(
                schema: "mpsi",
                table: "ProductAttributeDefinition",
                columns: new[] { "Id", "AllowedValuesJson", "CategoryId", "Code", "DataType", "EconomicDimension", "IsActive", "IsCritical", "IsEconomicInput", "IsRequiredForApproval", "MatchingWeight", "Name", "Role", "UnitId" },
                values: new object[,]
                {
                    { 24, null, 6, "LONGITUD_TUBO_M", 2, 2, true, false, true, false, 1m, "Longitud de tubo", 2, 7 },
                    { 25, null, 7, "USO", 1, null, true, true, false, true, 4m, "Uso", 1, null },
                    { 26, null, 7, "DIAMETRO", 1, null, true, true, false, true, 4m, "Diámetro", 1, null },
                    { 27, null, 7, "RDE_CLASE", 1, null, true, true, false, true, 3m, "RDE o clase", 1, null }
                });

            migrationBuilder.InsertData(
                schema: "mpsi",
                table: "ProductAttributeDefinition",
                columns: new[] { "Id", "AllowedValuesJson", "AllowsVariant", "CategoryId", "Code", "DataType", "EconomicDimension", "IsActive", "IsCritical", "IsEconomicInput", "IsRequiredForApproval", "MatchingWeight", "Name", "Role", "UnitId" },
                values: new object[] { 28, null, true, 7, "TIPO_UNION", 1, null, true, false, false, false, 1m, "Tipo de unión", 1, null });

            migrationBuilder.InsertData(
                schema: "mpsi",
                table: "ProductAttributeDefinition",
                columns: new[] { "Id", "AllowedValuesJson", "CategoryId", "Code", "DataType", "EconomicDimension", "IsActive", "IsCritical", "IsEconomicInput", "IsRequiredForApproval", "MatchingWeight", "Name", "Role", "UnitId" },
                values: new object[] { 29, null, 7, "LONGITUD_TUBO_M", 2, 2, true, false, true, false, 1m, "Longitud de tubo", 2, 7 });

            migrationBuilder.CreateIndex(
                name: "IX_ImportBatch_Archivo",
                schema: "mpsi",
                table: "ImportBatch",
                columns: new[] { "SupplierId", "FileHash" },
                unique: true,
                filter: "[Status] <> 7 AND [Status] <> 8");

            migrationBuilder.CreateIndex(
                name: "IX_ImportBatch_Procesando",
                schema: "mpsi",
                table: "ImportBatch",
                column: "SupplierId",
                unique: true,
                filter: "[Status] = 4");

            migrationBuilder.CreateIndex(
                name: "IX_ImportRow_ImportBatchId_RowNumber",
                schema: "mpsi",
                table: "ImportRow",
                columns: new[] { "ImportBatchId", "RowNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ImportRowResult_ResolvedUnitId",
                schema: "mpsi",
                table: "ImportRowResult",
                column: "ResolvedUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_ImportRowResult_SupplierProductId",
                schema: "mpsi",
                table: "ImportRowResult",
                column: "SupplierProductId");

            migrationBuilder.CreateIndex(
                name: "IX_MatchCandidate_CandidateProductId",
                schema: "mpsi",
                table: "MatchCandidate",
                column: "CandidateProductId");

            migrationBuilder.CreateIndex(
                name: "IX_MatchCandidate_CandidateSupplierProductId",
                schema: "mpsi",
                table: "MatchCandidate",
                column: "CandidateSupplierProductId");

            migrationBuilder.CreateIndex(
                name: "IX_MatchCandidate_MatchClusterId",
                schema: "mpsi",
                table: "MatchCandidate",
                column: "MatchClusterId");

            migrationBuilder.CreateIndex(
                name: "IX_MatchCandidate_MatchRunId_Status",
                schema: "mpsi",
                table: "MatchCandidate",
                columns: new[] { "MatchRunId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_MatchCandidate_ModoA",
                schema: "mpsi",
                table: "MatchCandidate",
                columns: new[] { "MatchRunId", "SupplierProductId", "CandidateSupplierProductId" },
                unique: true,
                filter: "[CandidateSupplierProductId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MatchCandidate_ModoB",
                schema: "mpsi",
                table: "MatchCandidate",
                columns: new[] { "MatchRunId", "SupplierProductId", "CandidateProductId" },
                unique: true,
                filter: "[CandidateProductId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MatchCandidate_SupplierProductId",
                schema: "mpsi",
                table: "MatchCandidate",
                column: "SupplierProductId");

            migrationBuilder.CreateIndex(
                name: "IX_MatchCluster_CategoryId",
                schema: "mpsi",
                table: "MatchCluster",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_MatchCluster_MatchRunId",
                schema: "mpsi",
                table: "MatchCluster",
                column: "MatchRunId");

            migrationBuilder.CreateIndex(
                name: "IX_MatchCluster_ResultProductId",
                schema: "mpsi",
                table: "MatchCluster",
                column: "ResultProductId");

            migrationBuilder.CreateIndex(
                name: "IX_MatchClusterMember_Abierto",
                schema: "mpsi",
                table: "MatchClusterMember",
                column: "SupplierProductId",
                unique: true,
                filter: "[IsOpen] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_MatchClusterMember_AlternativeClusterId",
                schema: "mpsi",
                table: "MatchClusterMember",
                column: "AlternativeClusterId");

            migrationBuilder.CreateIndex(
                name: "IX_MatchClusterMember_MatchClusterId_SupplierId",
                schema: "mpsi",
                table: "MatchClusterMember",
                columns: new[] { "MatchClusterId", "SupplierId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MatchClusterMember_SupplierId",
                schema: "mpsi",
                table: "MatchClusterMember",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_MatchRejection_Producto",
                schema: "mpsi",
                table: "MatchRejection",
                columns: new[] { "SupplierProductId", "TargetProductId" },
                unique: true,
                filter: "[TargetProductId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MatchRejection_Referencia",
                schema: "mpsi",
                table: "MatchRejection",
                columns: new[] { "SupplierProductId", "TargetSupplierProductId" },
                unique: true,
                filter: "[TargetSupplierProductId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MatchRejection_TargetProductId",
                schema: "mpsi",
                table: "MatchRejection",
                column: "TargetProductId");

            migrationBuilder.CreateIndex(
                name: "IX_MatchRejection_TargetSupplierProductId",
                schema: "mpsi",
                table: "MatchRejection",
                column: "TargetSupplierProductId");

            migrationBuilder.CreateIndex(
                name: "IX_MatchRun_Activa",
                schema: "mpsi",
                table: "MatchRun",
                column: "Status",
                unique: true,
                filter: "[Status] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_ProcessingJob_Status_NextAttemptAt",
                schema: "mpsi",
                table: "ProcessingJob",
                columns: new[] { "Status", "NextAttemptAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Product_BaseUnitId",
                schema: "mpsi",
                table: "Product",
                column: "BaseUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_Product_CategoryId",
                schema: "mpsi",
                table: "Product",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Product_OfficialCode",
                schema: "mpsi",
                table: "Product",
                column: "OfficialCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductAttributeDefinition_CategoryId_Code",
                schema: "mpsi",
                table: "ProductAttributeDefinition",
                columns: new[] { "CategoryId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductAttributeDefinition_UnitId",
                schema: "mpsi",
                table: "ProductAttributeDefinition",
                column: "UnitId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductAttributeValue_AttributeId",
                schema: "mpsi",
                table: "ProductAttributeValue",
                column: "AttributeId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductCategory_Code",
                schema: "mpsi",
                table: "ProductCategory",
                column: "Code",
                unique: true,
                filter: "[Code] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ProductCategory_ParentCategoryId",
                schema: "mpsi",
                table: "ProductCategory",
                column: "ParentCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductMapping_Aprobado",
                schema: "mpsi",
                table: "ProductMapping",
                column: "SupplierProductId",
                unique: true,
                filter: "[MappingStatus] = 2");

            migrationBuilder.CreateIndex(
                name: "IX_ProductMapping_ProductId",
                schema: "mpsi",
                table: "ProductMapping",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductPrice_ImportBatchId",
                schema: "mpsi",
                table: "ProductPrice",
                column: "ImportBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductPrice_ImportRowId",
                schema: "mpsi",
                table: "ProductPrice",
                column: "ImportRowId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductPrice_SupplierProductId_CapturedAt",
                schema: "mpsi",
                table: "ProductPrice",
                columns: new[] { "SupplierProductId", "CapturedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductPrice_SupplierUnitId",
                schema: "mpsi",
                table: "ProductPrice",
                column: "SupplierUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductRelationship_ProductId_RelatedProductId_RelationType",
                schema: "mpsi",
                table: "ProductRelationship",
                columns: new[] { "ProductId", "RelatedProductId", "RelationType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductRelationship_RelatedProductId",
                schema: "mpsi",
                table: "ProductRelationship",
                column: "RelatedProductId");

            migrationBuilder.CreateIndex(
                name: "IX_Supplier_Code",
                schema: "mpsi",
                table: "Supplier",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierProduct_CategoryId",
                schema: "mpsi",
                table: "SupplierProduct",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierProduct_SupplierId_SupplierCode",
                schema: "mpsi",
                table: "SupplierProduct",
                columns: new[] { "SupplierId", "SupplierCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierProduct_SupplierUnitId",
                schema: "mpsi",
                table: "SupplierProduct",
                column: "SupplierUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierProductAttribute_AttributeId",
                schema: "mpsi",
                table: "SupplierProductAttribute",
                column: "AttributeId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierProductHistory_ImportBatchId",
                schema: "mpsi",
                table: "SupplierProductHistory",
                column: "ImportBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierProductHistory_SupplierProductId",
                schema: "mpsi",
                table: "SupplierProductHistory",
                column: "SupplierProductId");

            migrationBuilder.CreateIndex(
                name: "IX_UnitAlias_Alias",
                schema: "mpsi",
                table: "UnitAlias",
                column: "Alias",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UnitAlias_UnitId",
                schema: "mpsi",
                table: "UnitAlias",
                column: "UnitId");

            migrationBuilder.CreateIndex(
                name: "IX_UnitConversion_Categoria",
                schema: "mpsi",
                table: "UnitConversion",
                columns: new[] { "FromUnitId", "ToUnitId", "CategoryId" },
                unique: true,
                filter: "[CategoryId] IS NOT NULL AND [IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_UnitConversion_CategoryId",
                schema: "mpsi",
                table: "UnitConversion",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_UnitConversion_Global",
                schema: "mpsi",
                table: "UnitConversion",
                columns: new[] { "FromUnitId", "ToUnitId" },
                unique: true,
                filter: "[CategoryId] IS NULL AND [ProductId] IS NULL AND [IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_UnitConversion_ProductId",
                schema: "mpsi",
                table: "UnitConversion",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_UnitConversion_Producto",
                schema: "mpsi",
                table: "UnitConversion",
                columns: new[] { "FromUnitId", "ToUnitId", "ProductId" },
                unique: true,
                filter: "[ProductId] IS NOT NULL AND [IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_UnitConversion_ToUnitId",
                schema: "mpsi",
                table: "UnitConversion",
                column: "ToUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_UnitOfMeasure_Code",
                schema: "mpsi",
                table: "UnitOfMeasure",
                column: "Code",
                unique: true);

            migrationBuilder.Sql("""
                IF NOT EXISTS (SELECT 1 FROM sys.sequences WHERE name = N'ProductCodeSeq' AND schema_id = SCHEMA_ID(N'mpsi'))
                    CREATE SEQUENCE mpsi.ProductCodeSeq AS int START WITH 1 INCREMENT BY 1;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP SEQUENCE IF EXISTS mpsi.ProductCodeSeq;");

            migrationBuilder.DropTable(
                name: "CatalogState",
                schema: "mpsi");

            migrationBuilder.DropTable(
                name: "CategoryAllowedDimension",
                schema: "mpsi");

            migrationBuilder.DropTable(
                name: "ImportRowResult",
                schema: "mpsi");

            migrationBuilder.DropTable(
                name: "MatchCandidate",
                schema: "mpsi");

            migrationBuilder.DropTable(
                name: "MatchClusterMember",
                schema: "mpsi");

            migrationBuilder.DropTable(
                name: "MatchRejection",
                schema: "mpsi");

            migrationBuilder.DropTable(
                name: "ProcessingJob",
                schema: "mpsi");

            migrationBuilder.DropTable(
                name: "ProductAttributeValue",
                schema: "mpsi");

            migrationBuilder.DropTable(
                name: "ProductMapping",
                schema: "mpsi");

            migrationBuilder.DropTable(
                name: "ProductPrice",
                schema: "mpsi");

            migrationBuilder.DropTable(
                name: "ProductRelationship",
                schema: "mpsi");

            migrationBuilder.DropTable(
                name: "SupplierProductAttribute",
                schema: "mpsi");

            migrationBuilder.DropTable(
                name: "SupplierProductHistory",
                schema: "mpsi");

            migrationBuilder.DropTable(
                name: "SupplierProductIdentifier",
                schema: "mpsi");

            migrationBuilder.DropTable(
                name: "UnitAlias",
                schema: "mpsi");

            migrationBuilder.DropTable(
                name: "UnitConversion",
                schema: "mpsi");

            migrationBuilder.DropTable(
                name: "MatchCluster",
                schema: "mpsi");

            migrationBuilder.DropTable(
                name: "ImportRow",
                schema: "mpsi");

            migrationBuilder.DropTable(
                name: "ProductAttributeDefinition",
                schema: "mpsi");

            migrationBuilder.DropTable(
                name: "SupplierProduct",
                schema: "mpsi");

            migrationBuilder.DropTable(
                name: "MatchRun",
                schema: "mpsi");

            migrationBuilder.DropTable(
                name: "Product",
                schema: "mpsi");

            migrationBuilder.DropTable(
                name: "ImportBatch",
                schema: "mpsi");

            migrationBuilder.DropTable(
                name: "ProductCategory",
                schema: "mpsi");

            migrationBuilder.DropTable(
                name: "UnitOfMeasure",
                schema: "mpsi");

            migrationBuilder.DropTable(
                name: "Supplier",
                schema: "mpsi");

            migrationBuilder.DeleteData(
                table: "MenuOpcionTipoUsuario",
                keyColumns: new[] { "MenuOpcionId", "TipoUsuarioId" },
                keyValues: new object[] { 35, 1 });

            migrationBuilder.DeleteData(
                table: "MenuOpcionTipoUsuario",
                keyColumns: new[] { "MenuOpcionId", "TipoUsuarioId" },
                keyValues: new object[] { 36, 1 });

            migrationBuilder.DeleteData(
                table: "MenuOpcionTipoUsuario",
                keyColumns: new[] { "MenuOpcionId", "TipoUsuarioId" },
                keyValues: new object[] { 37, 1 });

            migrationBuilder.DeleteData(
                table: "MenuOpcionTipoUsuario",
                keyColumns: new[] { "MenuOpcionId", "TipoUsuarioId" },
                keyValues: new object[] { 38, 1 });

            migrationBuilder.DeleteData(
                table: "MenuOpcionTipoUsuario",
                keyColumns: new[] { "MenuOpcionId", "TipoUsuarioId" },
                keyValues: new object[] { 39, 1 });

            migrationBuilder.DeleteData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 36);

            migrationBuilder.DeleteData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 37);

            migrationBuilder.DeleteData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 38);

            migrationBuilder.DeleteData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 39);

            migrationBuilder.DeleteData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 35);
        }
    }
}
