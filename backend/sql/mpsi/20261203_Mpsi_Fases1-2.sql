BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF SCHEMA_ID(N'mpsi') IS NULL EXEC(N'CREATE SCHEMA [mpsi];');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[CatalogState] (
        [Id] int NOT NULL IDENTITY,
        [ConfigVersion] int NOT NULL,
        [NormalizationVersion] int NOT NULL,
        CONSTRAINT [PK_CatalogState] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[MatchRun] (
        [Id] int NOT NULL IDENTITY,
        [StartedAt] datetime2 NOT NULL,
        [CompletedAt] datetime2 NULL,
        [TriggeredBy] int NOT NULL,
        [Scope] nvarchar(200) NOT NULL,
        [ConfigVersion] int NOT NULL,
        [NormalizationVersion] int NOT NULL,
        [ThresholdsJson] nvarchar(max) NOT NULL,
        [WeightsJson] nvarchar(max) NOT NULL,
        [Status] int NOT NULL,
        CONSTRAINT [PK_MatchRun] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[ProcessingJob] (
        [Id] int NOT NULL IDENTITY,
        [JobType] int NOT NULL,
        [TargetId] int NOT NULL,
        [Status] int NOT NULL,
        [Attempts] int NOT NULL,
        [MaxAttempts] int NOT NULL DEFAULT 3,
        [NextAttemptAt] datetime2 NULL,
        [LockedBy] nvarchar(64) NULL,
        [LockedAt] datetime2 NULL,
        [LeaseExpiresAt] datetime2 NULL,
        [LastError] nvarchar(500) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [CompletedAt] datetime2 NULL,
        CONSTRAINT [PK_ProcessingJob] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[ProductCategory] (
        [Id] int NOT NULL IDENTITY,
        [ParentCategoryId] int NULL,
        [Name] nvarchar(80) NOT NULL,
        [Code] nvarchar(40) NULL,
        [UnitIsIdentity] bit NOT NULL DEFAULT CAST(0 AS bit),
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        CONSTRAINT [PK_ProductCategory] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ProductCategory_ProductCategory_ParentCategoryId] FOREIGN KEY ([ParentCategoryId]) REFERENCES [mpsi].[ProductCategory] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[Supplier] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(10) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [TaxId] nvarchar(20) NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2 NOT NULL,
        [CreatedBy] int NULL,
        CONSTRAINT [PK_Supplier] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[UnitOfMeasure] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(20) NOT NULL,
        [Name] nvarchar(80) NOT NULL,
        [Dimension] int NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        CONSTRAINT [PK_UnitOfMeasure] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[CategoryAllowedDimension] (
        [CategoryId] int NOT NULL,
        [Dimension] int NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        CONSTRAINT [PK_CategoryAllowedDimension] PRIMARY KEY ([CategoryId], [Dimension]),
        CONSTRAINT [FK_CategoryAllowedDimension_ProductCategory_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [mpsi].[ProductCategory] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[ImportBatch] (
        [Id] int NOT NULL IDENTITY,
        [SupplierId] int NOT NULL,
        [OriginalFileName] nvarchar(260) NOT NULL,
        [FileHash] nvarchar(64) NOT NULL,
        [SheetName] nvarchar(128) NULL,
        [HeaderRowNumber] int NULL,
        [ColumnMappingJson] nvarchar(max) NULL,
        [ImportedAt] datetime2 NOT NULL,
        [ImportedBy] int NOT NULL,
        [Status] int NOT NULL,
        [TotalRows] int NOT NULL,
        [ValidRows] int NOT NULL,
        [ErrorRows] int NOT NULL,
        [DuplicateRows] int NOT NULL,
        [SkippedRows] int NOT NULL,
        [ErrorSummary] nvarchar(1000) NULL,
        [CorrelationId] nvarchar(64) NULL,
        CONSTRAINT [PK_ImportBatch] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ImportBatch_Supplier_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [mpsi].[Supplier] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[Product] (
        [Id] int NOT NULL IDENTITY,
        [OfficialCode] nvarchar(20) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Description] nvarchar(1000) NULL,
        [CategoryId] int NOT NULL,
        [BaseUnitId] int NOT NULL,
        [Status] int NOT NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [CreatedBy] int NOT NULL,
        [UpdatedAt] datetime2 NULL,
        [UpdatedBy] int NULL,
        CONSTRAINT [PK_Product] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Product_Status] CHECK ([Status] IN (1, 2, 3, 4)),
        CONSTRAINT [FK_Product_ProductCategory_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [mpsi].[ProductCategory] ([Id]),
        CONSTRAINT [FK_Product_UnitOfMeasure_BaseUnitId] FOREIGN KEY ([BaseUnitId]) REFERENCES [mpsi].[UnitOfMeasure] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[ProductAttributeDefinition] (
        [Id] int NOT NULL IDENTITY,
        [CategoryId] int NOT NULL,
        [Code] nvarchar(40) NOT NULL,
        [Name] nvarchar(120) NOT NULL,
        [DataType] int NOT NULL,
        [UnitId] int NULL,
        [Role] int NOT NULL,
        [IsCritical] bit NOT NULL,
        [MatchingWeight] decimal(5,2) NOT NULL DEFAULT 1.0,
        [AllowsVariant] bit NOT NULL DEFAULT CAST(0 AS bit),
        [IsEconomicInput] bit NOT NULL,
        [EconomicDimension] int NULL,
        [IsRequiredForApproval] bit NOT NULL,
        [AllowedValuesJson] nvarchar(max) NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        CONSTRAINT [PK_ProductAttributeDefinition] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ProductAttributeDefinition_Economico] CHECK (([IsEconomicInput] = 0 OR [EconomicDimension] IS NOT NULL)),
        CONSTRAINT [CK_ProductAttributeDefinition_Peso] CHECK ([MatchingWeight] > 0),
        CONSTRAINT [CK_ProductAttributeDefinition_Variante] CHECK (NOT ([IsCritical] = 1 AND [AllowsVariant] = 1)),
        CONSTRAINT [FK_ProductAttributeDefinition_ProductCategory_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [mpsi].[ProductCategory] ([Id]),
        CONSTRAINT [FK_ProductAttributeDefinition_UnitOfMeasure_UnitId] FOREIGN KEY ([UnitId]) REFERENCES [mpsi].[UnitOfMeasure] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[SupplierProduct] (
        [Id] int NOT NULL IDENTITY,
        [SupplierId] int NOT NULL,
        [SupplierCode] nvarchar(60) NOT NULL,
        [OriginalDescription] nvarchar(1000) NOT NULL,
        [NormalizedDescription] nvarchar(1000) NULL,
        [DescriptionHash] nvarchar(64) NOT NULL,
        [IdentityFingerprint] nvarchar(64) NULL,
        [ApprovalIdentityFingerprint] nvarchar(64) NULL,
        [VariantFingerprint] nvarchar(64) NULL,
        [PresentationFingerprint] nvarchar(64) NULL,
        [CategoryId] int NULL,
        [CategorySource] int NOT NULL,
        [CategoryRuleId] nvarchar(80) NULL,
        [SupplierUnitId] int NULL,
        [IdentityStatus] int NOT NULL,
        [NormalizationVersion] int NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SupplierProduct] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SupplierProduct_ProductCategory_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [mpsi].[ProductCategory] ([Id]),
        CONSTRAINT [FK_SupplierProduct_Supplier_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [mpsi].[Supplier] ([Id]),
        CONSTRAINT [FK_SupplierProduct_UnitOfMeasure_SupplierUnitId] FOREIGN KEY ([SupplierUnitId]) REFERENCES [mpsi].[UnitOfMeasure] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[UnitAlias] (
        [Id] int NOT NULL IDENTITY,
        [Alias] nvarchar(40) NOT NULL,
        [UnitId] int NOT NULL,
        CONSTRAINT [PK_UnitAlias] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_UnitAlias_UnitOfMeasure_UnitId] FOREIGN KEY ([UnitId]) REFERENCES [mpsi].[UnitOfMeasure] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[ImportRow] (
        [Id] int NOT NULL IDENTITY,
        [ImportBatchId] int NOT NULL,
        [RowNumber] int NOT NULL,
        [RawCode] nvarchar(60) NULL,
        [RawDescription] nvarchar(1000) NULL,
        [RawUnit] nvarchar(40) NULL,
        [RawPrice] nvarchar(40) NULL,
        [RawPayloadJson] nvarchar(max) NULL,
        CONSTRAINT [PK_ImportRow] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ImportRow_ImportBatch_ImportBatchId] FOREIGN KEY ([ImportBatchId]) REFERENCES [mpsi].[ImportBatch] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[MatchCluster] (
        [Id] int NOT NULL IDENTITY,
        [MatchRunId] int NOT NULL,
        [CategoryId] int NOT NULL,
        [ProposedName] nvarchar(200) NULL,
        [ProposedAttributesJson] nvarchar(max) NOT NULL,
        [ClusterKind] int NOT NULL,
        [MinPairScore] decimal(6,2) NULL,
        [CompatibilityMatrixJson] nvarchar(max) NOT NULL,
        [Status] int NOT NULL,
        [ResultProductId] int NULL,
        [ReviewedBy] int NULL,
        [ReviewedAt] datetime2 NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_MatchCluster] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MatchCluster_MatchRun_MatchRunId] FOREIGN KEY ([MatchRunId]) REFERENCES [mpsi].[MatchRun] ([Id]),
        CONSTRAINT [FK_MatchCluster_ProductCategory_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [mpsi].[ProductCategory] ([Id]),
        CONSTRAINT [FK_MatchCluster_Product_ResultProductId] FOREIGN KEY ([ResultProductId]) REFERENCES [mpsi].[Product] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[ProductRelationship] (
        [Id] int NOT NULL IDENTITY,
        [ProductId] int NOT NULL,
        [RelatedProductId] int NOT NULL,
        [RelationType] int NOT NULL,
        [IsBidirectional] bit NOT NULL,
        [Reason] nvarchar(500) NULL,
        [ApprovedBy] int NOT NULL,
        [ApprovedAt] datetime2 NOT NULL,
        [Status] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_ProductRelationship] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ProductRelationship_Distintos] CHECK ([ProductId] <> [RelatedProductId]),
        CONSTRAINT [FK_ProductRelationship_Product_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [mpsi].[Product] ([Id]),
        CONSTRAINT [FK_ProductRelationship_Product_RelatedProductId] FOREIGN KEY ([RelatedProductId]) REFERENCES [mpsi].[Product] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[UnitConversion] (
        [Id] int NOT NULL IDENTITY,
        [FromUnitId] int NOT NULL,
        [ToUnitId] int NOT NULL,
        [Factor] decimal(18,6) NOT NULL,
        [CategoryId] int NULL,
        [ProductId] int NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        CONSTRAINT [PK_UnitConversion] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_UnitConversion_Alcance] CHECK (NOT ([CategoryId] IS NOT NULL AND [ProductId] IS NOT NULL)),
        CONSTRAINT [CK_UnitConversion_Distintas] CHECK ([FromUnitId] <> [ToUnitId]),
        CONSTRAINT [CK_UnitConversion_Factor] CHECK ([Factor] > 0),
        CONSTRAINT [FK_UnitConversion_ProductCategory_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [mpsi].[ProductCategory] ([Id]),
        CONSTRAINT [FK_UnitConversion_Product_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [mpsi].[Product] ([Id]),
        CONSTRAINT [FK_UnitConversion_UnitOfMeasure_FromUnitId] FOREIGN KEY ([FromUnitId]) REFERENCES [mpsi].[UnitOfMeasure] ([Id]),
        CONSTRAINT [FK_UnitConversion_UnitOfMeasure_ToUnitId] FOREIGN KEY ([ToUnitId]) REFERENCES [mpsi].[UnitOfMeasure] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[ProductAttributeValue] (
        [ProductId] int NOT NULL,
        [AttributeId] int NOT NULL,
        [ValueText] nvarchar(200) NULL,
        [ValueDecimal] decimal(18,6) NULL,
        [ValueInteger] int NULL,
        [ValueBoolean] bit NULL,
        CONSTRAINT [PK_ProductAttributeValue] PRIMARY KEY ([ProductId], [AttributeId]),
        CONSTRAINT [CK_ProductAttributeValue_UnValor] CHECK ((CASE WHEN [ValueText] IS NOT NULL THEN 1 ELSE 0 END + CASE WHEN [ValueDecimal] IS NOT NULL THEN 1 ELSE 0 END + CASE WHEN [ValueInteger] IS NOT NULL THEN 1 ELSE 0 END + CASE WHEN [ValueBoolean] IS NOT NULL THEN 1 ELSE 0 END) = 1),
        CONSTRAINT [FK_ProductAttributeValue_ProductAttributeDefinition_AttributeId] FOREIGN KEY ([AttributeId]) REFERENCES [mpsi].[ProductAttributeDefinition] ([Id]),
        CONSTRAINT [FK_ProductAttributeValue_Product_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [mpsi].[Product] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[MatchRejection] (
        [Id] int NOT NULL IDENTITY,
        [SupplierProductId] int NOT NULL,
        [TargetProductId] int NULL,
        [TargetSupplierProductId] int NULL,
        [SourceApprovalFingerprint] nvarchar(64) NOT NULL,
        [TargetApprovalFingerprint] nvarchar(64) NOT NULL,
        [NormalizationVersion] int NOT NULL,
        [RejectedBy] int NOT NULL,
        [RejectedAt] datetime2 NOT NULL,
        [Reason] nvarchar(500) NOT NULL,
        CONSTRAINT [PK_MatchRejection] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_MatchRejection_ParCanonico] CHECK ([TargetSupplierProductId] IS NULL OR [SupplierProductId] < [TargetSupplierProductId]),
        CONSTRAINT [CK_MatchRejection_UnDestino] CHECK (([TargetProductId] IS NOT NULL AND [TargetSupplierProductId] IS NULL) OR ([TargetProductId] IS NULL AND [TargetSupplierProductId] IS NOT NULL)),
        CONSTRAINT [FK_MatchRejection_Product_TargetProductId] FOREIGN KEY ([TargetProductId]) REFERENCES [mpsi].[Product] ([Id]),
        CONSTRAINT [FK_MatchRejection_SupplierProduct_SupplierProductId] FOREIGN KEY ([SupplierProductId]) REFERENCES [mpsi].[SupplierProduct] ([Id]),
        CONSTRAINT [FK_MatchRejection_SupplierProduct_TargetSupplierProductId] FOREIGN KEY ([TargetSupplierProductId]) REFERENCES [mpsi].[SupplierProduct] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[ProductMapping] (
        [Id] int NOT NULL IDENTITY,
        [SupplierProductId] int NOT NULL,
        [ProductId] int NOT NULL,
        [MappingStatus] int NOT NULL,
        [MappingType] int NOT NULL,
        [PresentationJson] nvarchar(max) NULL,
        [Score] decimal(6,2) NULL,
        [SourceMatchCandidateId] int NULL,
        [DecisionSource] int NOT NULL,
        [ApprovedBy] int NULL,
        [ApprovedAt] datetime2 NULL,
        [Reason] nvarchar(500) NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_ProductMapping] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ProductMapping_Aprobado] CHECK (([MappingStatus] <> 2 OR ([ApprovedBy] IS NOT NULL AND [ApprovedAt] IS NOT NULL AND [DecisionSource] = 1))),
        CONSTRAINT [CK_ProductMapping_Tipo] CHECK ([MappingType] IN (1, 2)),
        CONSTRAINT [FK_ProductMapping_Product_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [mpsi].[Product] ([Id]),
        CONSTRAINT [FK_ProductMapping_SupplierProduct_SupplierProductId] FOREIGN KEY ([SupplierProductId]) REFERENCES [mpsi].[SupplierProduct] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[SupplierProductAttribute] (
        [SupplierProductId] int NOT NULL,
        [AttributeId] int NOT NULL,
        [ValueText] nvarchar(200) NULL,
        [ValueDecimal] decimal(18,6) NULL,
        [ValueInteger] int NULL,
        [ValueBoolean] bit NULL,
        [RawFragment] nvarchar(200) NULL,
        [ExtractionRule] nvarchar(80) NULL,
        [Confidence] decimal(5,4) NOT NULL,
        [IsUnknown] bit NOT NULL,
        [Source] int NOT NULL,
        [SetBy] int NULL,
        [SetAt] datetime2 NULL,
        [NormalizationVersion] int NOT NULL,
        CONSTRAINT [PK_SupplierProductAttribute] PRIMARY KEY ([SupplierProductId], [AttributeId]),
        CONSTRAINT [CK_SupplierProductAttribute_Confianza] CHECK ([Confidence] >= 0 AND [Confidence] <= 1),
        CONSTRAINT [FK_SupplierProductAttribute_ProductAttributeDefinition_AttributeId] FOREIGN KEY ([AttributeId]) REFERENCES [mpsi].[ProductAttributeDefinition] ([Id]),
        CONSTRAINT [FK_SupplierProductAttribute_SupplierProduct_SupplierProductId] FOREIGN KEY ([SupplierProductId]) REFERENCES [mpsi].[SupplierProduct] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[SupplierProductHistory] (
        [Id] int NOT NULL IDENTITY,
        [SupplierProductId] int NOT NULL,
        [OriginalDescription] nvarchar(1000) NOT NULL,
        [DescriptionHash] nvarchar(64) NOT NULL,
        [IdentityFingerprint] nvarchar(64) NULL,
        [PresentationFingerprint] nvarchar(64) NULL,
        [SupplierUnitId] int NULL,
        [AttributesSnapshotJson] nvarchar(max) NULL,
        [NormalizationVersion] int NOT NULL,
        [ImportBatchId] int NOT NULL,
        [ValidFrom] datetime2 NOT NULL,
        [ValidTo] datetime2 NULL,
        CONSTRAINT [PK_SupplierProductHistory] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SupplierProductHistory_ImportBatch_ImportBatchId] FOREIGN KEY ([ImportBatchId]) REFERENCES [mpsi].[ImportBatch] ([Id]),
        CONSTRAINT [FK_SupplierProductHistory_SupplierProduct_SupplierProductId] FOREIGN KEY ([SupplierProductId]) REFERENCES [mpsi].[SupplierProduct] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[SupplierProductIdentifier] (
        [SupplierProductId] int NOT NULL,
        [Type] int NOT NULL,
        [Value] nvarchar(40) NOT NULL,
        [Brand] nvarchar(80) NULL,
        [SourceColumn] nvarchar(80) NULL,
        [IsValid] bit NOT NULL,
        [ValidationMessage] nvarchar(200) NULL,
        CONSTRAINT [PK_SupplierProductIdentifier] PRIMARY KEY ([SupplierProductId], [Type]),
        CONSTRAINT [FK_SupplierProductIdentifier_SupplierProduct_SupplierProductId] FOREIGN KEY ([SupplierProductId]) REFERENCES [mpsi].[SupplierProduct] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[ImportRowResult] (
        [ImportRowId] int NOT NULL,
        [ValidationStatus] int NOT NULL,
        [ValidationMessage] nvarchar(500) NULL,
        [OriginalParsedPrice] decimal(18,4) NULL,
        [ParsedPrice] decimal(18,4) NULL,
        [RequiredConfirmation] bit NOT NULL,
        [ConfirmationStatus] int NOT NULL,
        [ConfirmedBy] int NULL,
        [ConfirmedAt] datetime2 NULL,
        [ConfirmationReason] nvarchar(500) NULL,
        [UnitResolutionStatus] int NOT NULL,
        [ResolvedUnitId] int NULL,
        [SupplierProductId] int NULL,
        [ProcessedAt] datetime2 NULL,
        CONSTRAINT [PK_ImportRowResult] PRIMARY KEY ([ImportRowId]),
        CONSTRAINT [CK_ImportRowResult_Confirmacion] CHECK ((([RequiredConfirmation] = 1 AND [ConfirmationStatus] <> 1) OR ([RequiredConfirmation] = 0 AND [ConfirmationStatus] = 1))),
        CONSTRAINT [CK_ImportRowResult_Unidad] CHECK ((([ResolvedUnitId] IS NULL AND [UnitResolutionStatus] = 1) OR ([ResolvedUnitId] IS NOT NULL AND [UnitResolutionStatus] = 2))),
        CONSTRAINT [FK_ImportRowResult_ImportRow_ImportRowId] FOREIGN KEY ([ImportRowId]) REFERENCES [mpsi].[ImportRow] ([Id]),
        CONSTRAINT [FK_ImportRowResult_SupplierProduct_SupplierProductId] FOREIGN KEY ([SupplierProductId]) REFERENCES [mpsi].[SupplierProduct] ([Id]),
        CONSTRAINT [FK_ImportRowResult_UnitOfMeasure_ResolvedUnitId] FOREIGN KEY ([ResolvedUnitId]) REFERENCES [mpsi].[UnitOfMeasure] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[ProductPrice] (
        [Id] int NOT NULL IDENTITY,
        [SupplierProductId] int NOT NULL,
        [ImportBatchId] int NOT NULL,
        [ImportRowId] int NOT NULL,
        [RawUnitPrice] decimal(18,4) NOT NULL,
        [CurrencyCode] nvarchar(3) NOT NULL,
        [RawUnitText] nvarchar(40) NOT NULL,
        [SupplierUnitId] int NULL,
        [PriceConfirmationStatus] int NOT NULL,
        [PackageQuantity] decimal(18,4) NULL,
        [TaxIncluded] bit NULL,
        [TaxRate] decimal(9,6) NULL,
        [FreightAmount] decimal(18,4) NULL,
        [FreightBasis] int NULL,
        [FreightReferenceQuantity] decimal(18,4) NULL,
        [EffectiveDate] date NULL,
        [CapturedAt] datetime2 NOT NULL,
        [NormalizedUnitPrice] decimal(18,4) NULL,
        [NormalizedUnitId] int NULL,
        [NetQuantity] decimal(18,6) NULL,
        [PresentationFingerprint] nvarchar(64) NULL,
        [NormalizationStatus] int NOT NULL,
        [NormalizedAt] datetime2 NULL,
        [NormalizationVersion] int NULL,
        CONSTRAINT [PK_ProductPrice] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ProductPrice_Flete] CHECK (([FreightBasis] IS NULL AND [FreightAmount] IS NULL) OR ([FreightBasis] IS NOT NULL AND [FreightAmount] IS NOT NULL)),
        CONSTRAINT [CK_ProductPrice_FleteNoNegativo] CHECK ([FreightAmount] IS NULL OR [FreightAmount] >= 0),
        CONSTRAINT [CK_ProductPrice_FletePedido] CHECK (([FreightBasis] IS NULL OR [FreightBasis] <> 2 OR [FreightReferenceQuantity] > 0)),
        CONSTRAINT [CK_ProductPrice_Iva] CHECK ([TaxRate] IS NULL OR ([TaxRate] >= 0 AND [TaxRate] < 1)),
        CONSTRAINT [CK_ProductPrice_IvaIncluido] CHECK ([TaxIncluded] IS NULL OR [TaxIncluded] = 0 OR [TaxRate] IS NOT NULL),
        CONSTRAINT [CK_ProductPrice_UnidadPendiente] CHECK ((([SupplierUnitId] IS NULL AND [NormalizationStatus] = 4) OR ([SupplierUnitId] IS NOT NULL AND [NormalizationStatus] <> 4))),
        CONSTRAINT [FK_ProductPrice_ImportBatch_ImportBatchId] FOREIGN KEY ([ImportBatchId]) REFERENCES [mpsi].[ImportBatch] ([Id]),
        CONSTRAINT [FK_ProductPrice_ImportRow_ImportRowId] FOREIGN KEY ([ImportRowId]) REFERENCES [mpsi].[ImportRow] ([Id]),
        CONSTRAINT [FK_ProductPrice_SupplierProduct_SupplierProductId] FOREIGN KEY ([SupplierProductId]) REFERENCES [mpsi].[SupplierProduct] ([Id]),
        CONSTRAINT [FK_ProductPrice_UnitOfMeasure_SupplierUnitId] FOREIGN KEY ([SupplierUnitId]) REFERENCES [mpsi].[UnitOfMeasure] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[MatchCandidate] (
        [Id] int NOT NULL IDENTITY,
        [MatchRunId] int NOT NULL,
        [SupplierProductId] int NOT NULL,
        [CandidateProductId] int NULL,
        [CandidateSupplierProductId] int NULL,
        [MatchClusterId] int NULL,
        [RankFromSource] int NOT NULL,
        [RankFromCandidate] int NULL,
        [TextScore] decimal(6,2) NOT NULL,
        [AttributeScore] decimal(6,2) NULL,
        [FinalScore] decimal(6,2) NOT NULL,
        [CriticalCompatibility] int NOT NULL,
        [PairCompatibility] int NOT NULL,
        [SuggestedRelation] int NOT NULL,
        [ConfidenceBand] int NOT NULL,
        [ExplanationJson] nvarchar(max) NOT NULL,
        [Status] int NOT NULL,
        [EvaluationReason] int NOT NULL,
        [InboxVisibleFromSource] bit NOT NULL,
        [InboxVisibleFromCandidate] bit NOT NULL,
        [GeneratedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_MatchCandidate] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_MatchCandidate_ParCanonico] CHECK ([CandidateSupplierProductId] IS NULL OR [CandidateSupplierProductId] > [SupplierProductId]),
        CONSTRAINT [CK_MatchCandidate_UnDestino] CHECK (([CandidateProductId] IS NOT NULL AND [CandidateSupplierProductId] IS NULL) OR ([CandidateProductId] IS NULL AND [CandidateSupplierProductId] IS NOT NULL)),
        CONSTRAINT [FK_MatchCandidate_MatchCluster_MatchClusterId] FOREIGN KEY ([MatchClusterId]) REFERENCES [mpsi].[MatchCluster] ([Id]),
        CONSTRAINT [FK_MatchCandidate_MatchRun_MatchRunId] FOREIGN KEY ([MatchRunId]) REFERENCES [mpsi].[MatchRun] ([Id]),
        CONSTRAINT [FK_MatchCandidate_Product_CandidateProductId] FOREIGN KEY ([CandidateProductId]) REFERENCES [mpsi].[Product] ([Id]),
        CONSTRAINT [FK_MatchCandidate_SupplierProduct_CandidateSupplierProductId] FOREIGN KEY ([CandidateSupplierProductId]) REFERENCES [mpsi].[SupplierProduct] ([Id]),
        CONSTRAINT [FK_MatchCandidate_SupplierProduct_SupplierProductId] FOREIGN KEY ([SupplierProductId]) REFERENCES [mpsi].[SupplierProduct] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE TABLE [mpsi].[MatchClusterMember] (
        [MatchClusterId] int NOT NULL,
        [SupplierProductId] int NOT NULL,
        [SupplierId] int NOT NULL,
        [MemberStatus] int NOT NULL,
        [AlternativeClusterId] int NULL,
        [IsOpen] bit NOT NULL,
        CONSTRAINT [PK_MatchClusterMember] PRIMARY KEY ([MatchClusterId], [SupplierProductId]),
        CONSTRAINT [FK_MatchClusterMember_MatchCluster_AlternativeClusterId] FOREIGN KEY ([AlternativeClusterId]) REFERENCES [mpsi].[MatchCluster] ([Id]),
        CONSTRAINT [FK_MatchClusterMember_MatchCluster_MatchClusterId] FOREIGN KEY ([MatchClusterId]) REFERENCES [mpsi].[MatchCluster] ([Id]),
        CONSTRAINT [FK_MatchClusterMember_SupplierProduct_SupplierProductId] FOREIGN KEY ([SupplierProductId]) REFERENCES [mpsi].[SupplierProduct] ([Id]),
        CONSTRAINT [FK_MatchClusterMember_Supplier_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [mpsi].[Supplier] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'ConfigVersion', N'NormalizationVersion') AND [object_id] = OBJECT_ID(N'[mpsi].[CatalogState]'))
        SET IDENTITY_INSERT [mpsi].[CatalogState] ON;
    EXEC(N'INSERT INTO [mpsi].[CatalogState] ([Id], [ConfigVersion], [NormalizationVersion])
    VALUES (1, 1, 1)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'ConfigVersion', N'NormalizationVersion') AND [object_id] = OBJECT_ID(N'[mpsi].[CatalogState]'))
        SET IDENTITY_INSERT [mpsi].[CatalogState] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Descripcion', N'Icono', N'Orden', N'PadreId', N'Url') AND [object_id] = OBJECT_ID(N'[MenuOpciones]'))
        SET IDENTITY_INSERT [MenuOpciones] ON;
    EXEC(N'INSERT INTO [MenuOpciones] ([Id], [Descripcion], [Icono], [Orden], [PadreId], [Url])
    VALUES (35, N''MPSI'', N''package'', 7, NULL, N''/mpsi'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Descripcion', N'Icono', N'Orden', N'PadreId', N'Url') AND [object_id] = OBJECT_ID(N'[MenuOpciones]'))
        SET IDENTITY_INSERT [MenuOpciones] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'IsActive', N'Name', N'ParentCategoryId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductCategory]'))
        SET IDENTITY_INSERT [mpsi].[ProductCategory] ON;
    EXEC(N'INSERT INTO [mpsi].[ProductCategory] ([Id], [Code], [IsActive], [Name], [ParentCategoryId])
    VALUES (1, N''CEMENTO'', CAST(1 AS bit), N''Cemento'', NULL),
    (2, N''ACERO'', CAST(1 AS bit), N''Acero'', NULL),
    (3, N''PVC'', CAST(1 AS bit), N''PVC'', NULL),
    (4, N''FERRETERIA'', CAST(1 AS bit), N''Ferretería'', NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'IsActive', N'Name', N'ParentCategoryId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductCategory]'))
        SET IDENTITY_INSERT [mpsi].[ProductCategory] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'CreatedBy', N'IsActive', N'Name', N'TaxId') AND [object_id] = OBJECT_ID(N'[mpsi].[Supplier]'))
        SET IDENTITY_INSERT [mpsi].[Supplier] ON;
    EXEC(N'INSERT INTO [mpsi].[Supplier] ([Id], [Code], [CreatedAt], [CreatedBy], [IsActive], [Name], [TaxId])
    VALUES (1, N''AND'', ''2026-01-01T00:00:00.0000000Z'', NULL, CAST(1 AS bit), N''Proveedor simulado AND'', NULL),
    (2, N''NOR'', ''2026-01-01T00:00:00.0000000Z'', NULL, CAST(1 AS bit), N''Proveedor simulado NOR'', NULL),
    (3, N''OBR'', ''2026-01-01T00:00:00.0000000Z'', NULL, CAST(1 AS bit), N''Proveedor simulado OBR'', NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'CreatedBy', N'IsActive', N'Name', N'TaxId') AND [object_id] = OBJECT_ID(N'[mpsi].[Supplier]'))
        SET IDENTITY_INSERT [mpsi].[Supplier] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Dimension', N'IsActive', N'Name') AND [object_id] = OBJECT_ID(N'[mpsi].[UnitOfMeasure]'))
        SET IDENTITY_INSERT [mpsi].[UnitOfMeasure] ON;
    EXEC(N'INSERT INTO [mpsi].[UnitOfMeasure] ([Id], [Code], [Dimension], [IsActive], [Name])
    VALUES (1, N''UND'', 1, CAST(1 AS bit), N''Unidad''),
    (2, N''BULTO'', 5, CAST(1 AS bit), N''Bulto''),
    (3, N''BOLSA'', 5, CAST(1 AS bit), N''Bolsa''),
    (4, N''BARRA'', 1, CAST(1 AS bit), N''Barra''),
    (5, N''TUBO'', 1, CAST(1 AS bit), N''Tubo''),
    (6, N''KG'', 2, CAST(1 AS bit), N''Kilogramo''),
    (7, N''M'', 3, CAST(1 AS bit), N''Metro''),
    (8, N''GL'', 4, CAST(1 AS bit), N''Galón''),
    (9, N''ROLLO'', 5, CAST(1 AS bit), N''Rollo''),
    (10, N''CAJA'', 5, CAST(1 AS bit), N''Caja''),
    (11, N''TON'', 2, CAST(1 AS bit), N''Tonelada'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Dimension', N'IsActive', N'Name') AND [object_id] = OBJECT_ID(N'[mpsi].[UnitOfMeasure]'))
        SET IDENTITY_INSERT [mpsi].[UnitOfMeasure] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'CategoryId', N'Dimension', N'IsActive') AND [object_id] = OBJECT_ID(N'[mpsi].[CategoryAllowedDimension]'))
        SET IDENTITY_INSERT [mpsi].[CategoryAllowedDimension] ON;
    EXEC(N'INSERT INTO [mpsi].[CategoryAllowedDimension] ([CategoryId], [Dimension], [IsActive])
    VALUES (1, 2, CAST(1 AS bit)),
    (1, 5, CAST(1 AS bit)),
    (2, 1, CAST(1 AS bit)),
    (2, 2, CAST(1 AS bit)),
    (2, 3, CAST(1 AS bit)),
    (3, 1, CAST(1 AS bit)),
    (3, 3, CAST(1 AS bit)),
    (4, 1, CAST(1 AS bit)),
    (4, 2, CAST(1 AS bit)),
    (4, 5, CAST(1 AS bit))');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'CategoryId', N'Dimension', N'IsActive') AND [object_id] = OBJECT_ID(N'[mpsi].[CategoryAllowedDimension]'))
        SET IDENTITY_INSERT [mpsi].[CategoryAllowedDimension] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'MenuOpcionId', N'TipoUsuarioId') AND [object_id] = OBJECT_ID(N'[MenuOpcionTipoUsuario]'))
        SET IDENTITY_INSERT [MenuOpcionTipoUsuario] ON;
    EXEC(N'INSERT INTO [MenuOpcionTipoUsuario] ([MenuOpcionId], [TipoUsuarioId])
    VALUES (35, 1)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'MenuOpcionId', N'TipoUsuarioId') AND [object_id] = OBJECT_ID(N'[MenuOpcionTipoUsuario]'))
        SET IDENTITY_INSERT [MenuOpcionTipoUsuario] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Descripcion', N'Icono', N'Orden', N'PadreId', N'Url') AND [object_id] = OBJECT_ID(N'[MenuOpciones]'))
        SET IDENTITY_INSERT [MenuOpciones] ON;
    EXEC(N'INSERT INTO [MenuOpciones] ([Id], [Descripcion], [Icono], [Orden], [PadreId], [Url])
    VALUES (36, N''Importaciones'', N''file-up'', 1, 35, N''/mpsi/importaciones''),
    (37, N''Homologación'', N''clipboard-check'', 2, 35, N''/mpsi/homologacion''),
    (38, N''Catálogo'', N''ruler'', 3, 35, N''/mpsi/catalogo''),
    (39, N''Precios'', N''tags'', 4, 35, N''/mpsi/precios'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Descripcion', N'Icono', N'Orden', N'PadreId', N'Url') AND [object_id] = OBJECT_ID(N'[MenuOpciones]'))
        SET IDENTITY_INSERT [MenuOpciones] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AllowedValuesJson', N'CategoryId', N'Code', N'DataType', N'EconomicDimension', N'IsActive', N'IsCritical', N'IsEconomicInput', N'IsRequiredForApproval', N'MatchingWeight', N'Name', N'Role', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductAttributeDefinition]'))
        SET IDENTITY_INSERT [mpsi].[ProductAttributeDefinition] ON;
    EXEC(N'INSERT INTO [mpsi].[ProductAttributeDefinition] ([Id], [AllowedValuesJson], [CategoryId], [Code], [DataType], [EconomicDimension], [IsActive], [IsCritical], [IsEconomicInput], [IsRequiredForApproval], [MatchingWeight], [Name], [Role], [UnitId])
    VALUES (1, NULL, 1, N''TIPO'', 1, NULL, CAST(1 AS bit), CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), 3.0, N''Tipo'', 1, NULL),
    (2, NULL, 1, N''CLASIFICACION'', 1, NULL, CAST(1 AS bit), CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), 3.0, N''Clasificación'', 1, NULL),
    (3, NULL, 1, N''RESISTENCIA'', 1, NULL, CAST(1 AS bit), CAST(0 AS bit), CAST(0 AS bit), CAST(0 AS bit), 1.0, N''Resistencia'', 1, NULL),
    (4, NULL, 1, N''PESO_EMPAQUE_KG'', 2, 1, CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), CAST(0 AS bit), 1.0, N''Peso del empaque'', 2, 6),
    (5, NULL, 2, N''TIPO'', 1, NULL, CAST(1 AS bit), CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), 3.0, N''Tipo'', 1, NULL),
    (6, NULL, 2, N''DIAMETRO'', 1, NULL, CAST(1 AS bit), CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), 4.0, N''Diámetro'', 1, NULL),
    (7, NULL, 2, N''GRADO'', 1, NULL, CAST(1 AS bit), CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), 2.0, N''Grado'', 1, NULL),
    (8, NULL, 2, N''LONGITUD_BARRA_M'', 2, 2, CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), CAST(0 AS bit), 1.0, N''Longitud de barra'', 2, 7),
    (9, NULL, 2, N''PESO_ROLLO_KG'', 2, 1, CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), CAST(0 AS bit), 1.0, N''Peso por rollo'', 2, 6),
    (10, NULL, 3, N''USO'', 1, NULL, CAST(1 AS bit), CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), 4.0, N''Uso'', 1, NULL),
    (11, NULL, 3, N''DIAMETRO'', 1, NULL, CAST(1 AS bit), CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), 4.0, N''Diámetro'', 1, NULL),
    (12, NULL, 3, N''RDE_CLASE'', 1, NULL, CAST(1 AS bit), CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), 3.0, N''RDE o clase'', 1, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AllowedValuesJson', N'CategoryId', N'Code', N'DataType', N'EconomicDimension', N'IsActive', N'IsCritical', N'IsEconomicInput', N'IsRequiredForApproval', N'MatchingWeight', N'Name', N'Role', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductAttributeDefinition]'))
        SET IDENTITY_INSERT [mpsi].[ProductAttributeDefinition] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AllowedValuesJson', N'AllowsVariant', N'CategoryId', N'Code', N'DataType', N'EconomicDimension', N'IsActive', N'IsCritical', N'IsEconomicInput', N'IsRequiredForApproval', N'MatchingWeight', N'Name', N'Role', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductAttributeDefinition]'))
        SET IDENTITY_INSERT [mpsi].[ProductAttributeDefinition] ON;
    EXEC(N'INSERT INTO [mpsi].[ProductAttributeDefinition] ([Id], [AllowedValuesJson], [AllowsVariant], [CategoryId], [Code], [DataType], [EconomicDimension], [IsActive], [IsCritical], [IsEconomicInput], [IsRequiredForApproval], [MatchingWeight], [Name], [Role], [UnitId])
    VALUES (13, NULL, CAST(1 AS bit), 3, N''TIPO_UNION'', 1, NULL, CAST(1 AS bit), CAST(0 AS bit), CAST(0 AS bit), CAST(0 AS bit), 1.0, N''Tipo de unión'', 1, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AllowedValuesJson', N'AllowsVariant', N'CategoryId', N'Code', N'DataType', N'EconomicDimension', N'IsActive', N'IsCritical', N'IsEconomicInput', N'IsRequiredForApproval', N'MatchingWeight', N'Name', N'Role', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductAttributeDefinition]'))
        SET IDENTITY_INSERT [mpsi].[ProductAttributeDefinition] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AllowedValuesJson', N'CategoryId', N'Code', N'DataType', N'EconomicDimension', N'IsActive', N'IsCritical', N'IsEconomicInput', N'IsRequiredForApproval', N'MatchingWeight', N'Name', N'Role', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductAttributeDefinition]'))
        SET IDENTITY_INSERT [mpsi].[ProductAttributeDefinition] ON;
    EXEC(N'INSERT INTO [mpsi].[ProductAttributeDefinition] ([Id], [AllowedValuesJson], [CategoryId], [Code], [DataType], [EconomicDimension], [IsActive], [IsCritical], [IsEconomicInput], [IsRequiredForApproval], [MatchingWeight], [Name], [Role], [UnitId])
    VALUES (14, NULL, 3, N''LONGITUD_TUBO_M'', 2, 2, CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), CAST(0 AS bit), 1.0, N''Longitud de tubo'', 2, 7),
    (30, NULL, 4, N''TIPO'', 1, NULL, CAST(1 AS bit), CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), 4.0, N''Tipo'', 1, NULL),
    (31, NULL, 4, N''MEDIDA'', 1, NULL, CAST(1 AS bit), CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), 4.0, N''Medida'', 1, NULL),
    (32, NULL, 4, N''MATERIAL'', 1, NULL, CAST(1 AS bit), CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), 2.0, N''Material'', 1, NULL),
    (33, NULL, 4, N''CALIBRE'', 1, NULL, CAST(1 AS bit), CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), 2.0, N''Calibre'', 1, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AllowedValuesJson', N'CategoryId', N'Code', N'DataType', N'EconomicDimension', N'IsActive', N'IsCritical', N'IsEconomicInput', N'IsRequiredForApproval', N'MatchingWeight', N'Name', N'Role', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductAttributeDefinition]'))
        SET IDENTITY_INSERT [mpsi].[ProductAttributeDefinition] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AllowedValuesJson', N'AllowsVariant', N'CategoryId', N'Code', N'DataType', N'EconomicDimension', N'IsActive', N'IsCritical', N'IsEconomicInput', N'IsRequiredForApproval', N'MatchingWeight', N'Name', N'Role', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductAttributeDefinition]'))
        SET IDENTITY_INSERT [mpsi].[ProductAttributeDefinition] ON;
    EXEC(N'INSERT INTO [mpsi].[ProductAttributeDefinition] ([Id], [AllowedValuesJson], [AllowsVariant], [CategoryId], [Code], [DataType], [EconomicDimension], [IsActive], [IsCritical], [IsEconomicInput], [IsRequiredForApproval], [MatchingWeight], [Name], [Role], [UnitId])
    VALUES (34, NULL, CAST(1 AS bit), 4, N''ACABADO'', 1, NULL, CAST(1 AS bit), CAST(0 AS bit), CAST(0 AS bit), CAST(0 AS bit), 1.0, N''Acabado'', 1, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AllowedValuesJson', N'AllowsVariant', N'CategoryId', N'Code', N'DataType', N'EconomicDimension', N'IsActive', N'IsCritical', N'IsEconomicInput', N'IsRequiredForApproval', N'MatchingWeight', N'Name', N'Role', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductAttributeDefinition]'))
        SET IDENTITY_INSERT [mpsi].[ProductAttributeDefinition] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AllowedValuesJson', N'CategoryId', N'Code', N'DataType', N'EconomicDimension', N'IsActive', N'IsCritical', N'IsEconomicInput', N'IsRequiredForApproval', N'MatchingWeight', N'Name', N'Role', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductAttributeDefinition]'))
        SET IDENTITY_INSERT [mpsi].[ProductAttributeDefinition] ON;
    EXEC(N'INSERT INTO [mpsi].[ProductAttributeDefinition] ([Id], [AllowedValuesJson], [CategoryId], [Code], [DataType], [EconomicDimension], [IsActive], [IsCritical], [IsEconomicInput], [IsRequiredForApproval], [MatchingWeight], [Name], [Role], [UnitId])
    VALUES (35, NULL, 4, N''CANTIDAD_EMPAQUE'', 2, 4, CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), CAST(0 AS bit), 1.0, N''Cantidad por empaque'', 2, 1),
    (36, NULL, 4, N''PESO_KG'', 2, 1, CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), CAST(0 AS bit), 1.0, N''Peso'', 2, 6)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AllowedValuesJson', N'CategoryId', N'Code', N'DataType', N'EconomicDimension', N'IsActive', N'IsCritical', N'IsEconomicInput', N'IsRequiredForApproval', N'MatchingWeight', N'Name', N'Role', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductAttributeDefinition]'))
        SET IDENTITY_INSERT [mpsi].[ProductAttributeDefinition] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'IsActive', N'Name', N'ParentCategoryId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductCategory]'))
        SET IDENTITY_INSERT [mpsi].[ProductCategory] ON;
    EXEC(N'INSERT INTO [mpsi].[ProductCategory] ([Id], [Code], [IsActive], [Name], [ParentCategoryId])
    VALUES (5, N''PVC_PRESION'', CAST(1 AS bit), N''Presión'', 3),
    (6, N''PVC_SANITARIO'', CAST(1 AS bit), N''Sanitario'', 3),
    (7, N''PVC_CONDUIT'', CAST(1 AS bit), N''Conduit'', 3)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'IsActive', N'Name', N'ParentCategoryId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductCategory]'))
        SET IDENTITY_INSERT [mpsi].[ProductCategory] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Alias', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[UnitAlias]'))
        SET IDENTITY_INSERT [mpsi].[UnitAlias] ON;
    EXEC(N'INSERT INTO [mpsi].[UnitAlias] ([Id], [Alias], [UnitId])
    VALUES (1, N''und'', 1),
    (2, N''un'', 1),
    (3, N''unid'', 1),
    (4, N''u'', 1),
    (5, N''bto'', 2),
    (6, N''bulto'', 2),
    (7, N''mt'', 7),
    (8, N''mts'', 7),
    (9, N''m'', 7),
    (10, N''kg'', 6),
    (11, N''kgs'', 6)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Alias', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[UnitAlias]'))
        SET IDENTITY_INSERT [mpsi].[UnitAlias] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'CategoryId', N'Factor', N'FromUnitId', N'IsActive', N'ProductId', N'ToUnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[UnitConversion]'))
        SET IDENTITY_INSERT [mpsi].[UnitConversion] ON;
    EXEC(N'INSERT INTO [mpsi].[UnitConversion] ([Id], [CategoryId], [Factor], [FromUnitId], [IsActive], [ProductId], [ToUnitId])
    VALUES (1, NULL, 1000.0, 11, CAST(1 AS bit), NULL, 6)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'CategoryId', N'Factor', N'FromUnitId', N'IsActive', N'ProductId', N'ToUnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[UnitConversion]'))
        SET IDENTITY_INSERT [mpsi].[UnitConversion] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'MenuOpcionId', N'TipoUsuarioId') AND [object_id] = OBJECT_ID(N'[MenuOpcionTipoUsuario]'))
        SET IDENTITY_INSERT [MenuOpcionTipoUsuario] ON;
    EXEC(N'INSERT INTO [MenuOpcionTipoUsuario] ([MenuOpcionId], [TipoUsuarioId])
    VALUES (36, 1),
    (37, 1),
    (38, 1),
    (39, 1)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'MenuOpcionId', N'TipoUsuarioId') AND [object_id] = OBJECT_ID(N'[MenuOpcionTipoUsuario]'))
        SET IDENTITY_INSERT [MenuOpcionTipoUsuario] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AllowedValuesJson', N'CategoryId', N'Code', N'DataType', N'EconomicDimension', N'IsActive', N'IsCritical', N'IsEconomicInput', N'IsRequiredForApproval', N'MatchingWeight', N'Name', N'Role', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductAttributeDefinition]'))
        SET IDENTITY_INSERT [mpsi].[ProductAttributeDefinition] ON;
    EXEC(N'INSERT INTO [mpsi].[ProductAttributeDefinition] ([Id], [AllowedValuesJson], [CategoryId], [Code], [DataType], [EconomicDimension], [IsActive], [IsCritical], [IsEconomicInput], [IsRequiredForApproval], [MatchingWeight], [Name], [Role], [UnitId])
    VALUES (15, NULL, 5, N''USO'', 1, NULL, CAST(1 AS bit), CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), 4.0, N''Uso'', 1, NULL),
    (16, NULL, 5, N''DIAMETRO'', 1, NULL, CAST(1 AS bit), CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), 4.0, N''Diámetro'', 1, NULL),
    (17, NULL, 5, N''RDE_CLASE'', 1, NULL, CAST(1 AS bit), CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), 3.0, N''RDE o clase'', 1, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AllowedValuesJson', N'CategoryId', N'Code', N'DataType', N'EconomicDimension', N'IsActive', N'IsCritical', N'IsEconomicInput', N'IsRequiredForApproval', N'MatchingWeight', N'Name', N'Role', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductAttributeDefinition]'))
        SET IDENTITY_INSERT [mpsi].[ProductAttributeDefinition] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AllowedValuesJson', N'AllowsVariant', N'CategoryId', N'Code', N'DataType', N'EconomicDimension', N'IsActive', N'IsCritical', N'IsEconomicInput', N'IsRequiredForApproval', N'MatchingWeight', N'Name', N'Role', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductAttributeDefinition]'))
        SET IDENTITY_INSERT [mpsi].[ProductAttributeDefinition] ON;
    EXEC(N'INSERT INTO [mpsi].[ProductAttributeDefinition] ([Id], [AllowedValuesJson], [AllowsVariant], [CategoryId], [Code], [DataType], [EconomicDimension], [IsActive], [IsCritical], [IsEconomicInput], [IsRequiredForApproval], [MatchingWeight], [Name], [Role], [UnitId])
    VALUES (18, NULL, CAST(1 AS bit), 5, N''TIPO_UNION'', 1, NULL, CAST(1 AS bit), CAST(0 AS bit), CAST(0 AS bit), CAST(0 AS bit), 1.0, N''Tipo de unión'', 1, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AllowedValuesJson', N'AllowsVariant', N'CategoryId', N'Code', N'DataType', N'EconomicDimension', N'IsActive', N'IsCritical', N'IsEconomicInput', N'IsRequiredForApproval', N'MatchingWeight', N'Name', N'Role', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductAttributeDefinition]'))
        SET IDENTITY_INSERT [mpsi].[ProductAttributeDefinition] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AllowedValuesJson', N'CategoryId', N'Code', N'DataType', N'EconomicDimension', N'IsActive', N'IsCritical', N'IsEconomicInput', N'IsRequiredForApproval', N'MatchingWeight', N'Name', N'Role', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductAttributeDefinition]'))
        SET IDENTITY_INSERT [mpsi].[ProductAttributeDefinition] ON;
    EXEC(N'INSERT INTO [mpsi].[ProductAttributeDefinition] ([Id], [AllowedValuesJson], [CategoryId], [Code], [DataType], [EconomicDimension], [IsActive], [IsCritical], [IsEconomicInput], [IsRequiredForApproval], [MatchingWeight], [Name], [Role], [UnitId])
    VALUES (19, NULL, 5, N''LONGITUD_TUBO_M'', 2, 2, CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), CAST(0 AS bit), 1.0, N''Longitud de tubo'', 2, 7),
    (20, NULL, 6, N''USO'', 1, NULL, CAST(1 AS bit), CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), 4.0, N''Uso'', 1, NULL),
    (21, NULL, 6, N''DIAMETRO'', 1, NULL, CAST(1 AS bit), CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), 4.0, N''Diámetro'', 1, NULL),
    (22, NULL, 6, N''RDE_CLASE'', 1, NULL, CAST(1 AS bit), CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), 3.0, N''RDE o clase'', 1, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AllowedValuesJson', N'CategoryId', N'Code', N'DataType', N'EconomicDimension', N'IsActive', N'IsCritical', N'IsEconomicInput', N'IsRequiredForApproval', N'MatchingWeight', N'Name', N'Role', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductAttributeDefinition]'))
        SET IDENTITY_INSERT [mpsi].[ProductAttributeDefinition] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AllowedValuesJson', N'AllowsVariant', N'CategoryId', N'Code', N'DataType', N'EconomicDimension', N'IsActive', N'IsCritical', N'IsEconomicInput', N'IsRequiredForApproval', N'MatchingWeight', N'Name', N'Role', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductAttributeDefinition]'))
        SET IDENTITY_INSERT [mpsi].[ProductAttributeDefinition] ON;
    EXEC(N'INSERT INTO [mpsi].[ProductAttributeDefinition] ([Id], [AllowedValuesJson], [AllowsVariant], [CategoryId], [Code], [DataType], [EconomicDimension], [IsActive], [IsCritical], [IsEconomicInput], [IsRequiredForApproval], [MatchingWeight], [Name], [Role], [UnitId])
    VALUES (23, NULL, CAST(1 AS bit), 6, N''TIPO_UNION'', 1, NULL, CAST(1 AS bit), CAST(0 AS bit), CAST(0 AS bit), CAST(0 AS bit), 1.0, N''Tipo de unión'', 1, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AllowedValuesJson', N'AllowsVariant', N'CategoryId', N'Code', N'DataType', N'EconomicDimension', N'IsActive', N'IsCritical', N'IsEconomicInput', N'IsRequiredForApproval', N'MatchingWeight', N'Name', N'Role', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductAttributeDefinition]'))
        SET IDENTITY_INSERT [mpsi].[ProductAttributeDefinition] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AllowedValuesJson', N'CategoryId', N'Code', N'DataType', N'EconomicDimension', N'IsActive', N'IsCritical', N'IsEconomicInput', N'IsRequiredForApproval', N'MatchingWeight', N'Name', N'Role', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductAttributeDefinition]'))
        SET IDENTITY_INSERT [mpsi].[ProductAttributeDefinition] ON;
    EXEC(N'INSERT INTO [mpsi].[ProductAttributeDefinition] ([Id], [AllowedValuesJson], [CategoryId], [Code], [DataType], [EconomicDimension], [IsActive], [IsCritical], [IsEconomicInput], [IsRequiredForApproval], [MatchingWeight], [Name], [Role], [UnitId])
    VALUES (24, NULL, 6, N''LONGITUD_TUBO_M'', 2, 2, CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), CAST(0 AS bit), 1.0, N''Longitud de tubo'', 2, 7),
    (25, NULL, 7, N''USO'', 1, NULL, CAST(1 AS bit), CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), 4.0, N''Uso'', 1, NULL),
    (26, NULL, 7, N''DIAMETRO'', 1, NULL, CAST(1 AS bit), CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), 4.0, N''Diámetro'', 1, NULL),
    (27, NULL, 7, N''RDE_CLASE'', 1, NULL, CAST(1 AS bit), CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), 3.0, N''RDE o clase'', 1, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AllowedValuesJson', N'CategoryId', N'Code', N'DataType', N'EconomicDimension', N'IsActive', N'IsCritical', N'IsEconomicInput', N'IsRequiredForApproval', N'MatchingWeight', N'Name', N'Role', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductAttributeDefinition]'))
        SET IDENTITY_INSERT [mpsi].[ProductAttributeDefinition] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AllowedValuesJson', N'AllowsVariant', N'CategoryId', N'Code', N'DataType', N'EconomicDimension', N'IsActive', N'IsCritical', N'IsEconomicInput', N'IsRequiredForApproval', N'MatchingWeight', N'Name', N'Role', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductAttributeDefinition]'))
        SET IDENTITY_INSERT [mpsi].[ProductAttributeDefinition] ON;
    EXEC(N'INSERT INTO [mpsi].[ProductAttributeDefinition] ([Id], [AllowedValuesJson], [AllowsVariant], [CategoryId], [Code], [DataType], [EconomicDimension], [IsActive], [IsCritical], [IsEconomicInput], [IsRequiredForApproval], [MatchingWeight], [Name], [Role], [UnitId])
    VALUES (28, NULL, CAST(1 AS bit), 7, N''TIPO_UNION'', 1, NULL, CAST(1 AS bit), CAST(0 AS bit), CAST(0 AS bit), CAST(0 AS bit), 1.0, N''Tipo de unión'', 1, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AllowedValuesJson', N'AllowsVariant', N'CategoryId', N'Code', N'DataType', N'EconomicDimension', N'IsActive', N'IsCritical', N'IsEconomicInput', N'IsRequiredForApproval', N'MatchingWeight', N'Name', N'Role', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductAttributeDefinition]'))
        SET IDENTITY_INSERT [mpsi].[ProductAttributeDefinition] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AllowedValuesJson', N'CategoryId', N'Code', N'DataType', N'EconomicDimension', N'IsActive', N'IsCritical', N'IsEconomicInput', N'IsRequiredForApproval', N'MatchingWeight', N'Name', N'Role', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductAttributeDefinition]'))
        SET IDENTITY_INSERT [mpsi].[ProductAttributeDefinition] ON;
    EXEC(N'INSERT INTO [mpsi].[ProductAttributeDefinition] ([Id], [AllowedValuesJson], [CategoryId], [Code], [DataType], [EconomicDimension], [IsActive], [IsCritical], [IsEconomicInput], [IsRequiredForApproval], [MatchingWeight], [Name], [Role], [UnitId])
    VALUES (29, NULL, 7, N''LONGITUD_TUBO_M'', 2, 2, CAST(1 AS bit), CAST(0 AS bit), CAST(1 AS bit), CAST(0 AS bit), 1.0, N''Longitud de tubo'', 2, 7)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AllowedValuesJson', N'CategoryId', N'Code', N'DataType', N'EconomicDimension', N'IsActive', N'IsCritical', N'IsEconomicInput', N'IsRequiredForApproval', N'MatchingWeight', N'Name', N'Role', N'UnitId') AND [object_id] = OBJECT_ID(N'[mpsi].[ProductAttributeDefinition]'))
        SET IDENTITY_INSERT [mpsi].[ProductAttributeDefinition] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_ImportBatch_Archivo] ON [mpsi].[ImportBatch] ([SupplierId], [FileHash]) WHERE [Status] <> 7 AND [Status] <> 8');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_ImportBatch_Procesando] ON [mpsi].[ImportBatch] ([SupplierId]) WHERE [Status] = 4');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ImportRow_ImportBatchId_RowNumber] ON [mpsi].[ImportRow] ([ImportBatchId], [RowNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_ImportRowResult_ResolvedUnitId] ON [mpsi].[ImportRowResult] ([ResolvedUnitId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_ImportRowResult_SupplierProductId] ON [mpsi].[ImportRowResult] ([SupplierProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_MatchCandidate_CandidateProductId] ON [mpsi].[MatchCandidate] ([CandidateProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_MatchCandidate_CandidateSupplierProductId] ON [mpsi].[MatchCandidate] ([CandidateSupplierProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_MatchCandidate_MatchClusterId] ON [mpsi].[MatchCandidate] ([MatchClusterId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_MatchCandidate_MatchRunId_Status] ON [mpsi].[MatchCandidate] ([MatchRunId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_MatchCandidate_ModoA] ON [mpsi].[MatchCandidate] ([MatchRunId], [SupplierProductId], [CandidateSupplierProductId]) WHERE [CandidateSupplierProductId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_MatchCandidate_ModoB] ON [mpsi].[MatchCandidate] ([MatchRunId], [SupplierProductId], [CandidateProductId]) WHERE [CandidateProductId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_MatchCandidate_SupplierProductId] ON [mpsi].[MatchCandidate] ([SupplierProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_MatchCluster_CategoryId] ON [mpsi].[MatchCluster] ([CategoryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_MatchCluster_MatchRunId] ON [mpsi].[MatchCluster] ([MatchRunId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_MatchCluster_ResultProductId] ON [mpsi].[MatchCluster] ([ResultProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_MatchClusterMember_Abierto] ON [mpsi].[MatchClusterMember] ([SupplierProductId]) WHERE [IsOpen] = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_MatchClusterMember_AlternativeClusterId] ON [mpsi].[MatchClusterMember] ([AlternativeClusterId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE UNIQUE INDEX [IX_MatchClusterMember_MatchClusterId_SupplierId] ON [mpsi].[MatchClusterMember] ([MatchClusterId], [SupplierId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_MatchClusterMember_SupplierId] ON [mpsi].[MatchClusterMember] ([SupplierId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_MatchRejection_Producto] ON [mpsi].[MatchRejection] ([SupplierProductId], [TargetProductId]) WHERE [TargetProductId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_MatchRejection_Referencia] ON [mpsi].[MatchRejection] ([SupplierProductId], [TargetSupplierProductId]) WHERE [TargetSupplierProductId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_MatchRejection_TargetProductId] ON [mpsi].[MatchRejection] ([TargetProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_MatchRejection_TargetSupplierProductId] ON [mpsi].[MatchRejection] ([TargetSupplierProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_MatchRun_Activa] ON [mpsi].[MatchRun] ([Status]) WHERE [Status] = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_ProcessingJob_Status_NextAttemptAt] ON [mpsi].[ProcessingJob] ([Status], [NextAttemptAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_Product_BaseUnitId] ON [mpsi].[Product] ([BaseUnitId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_Product_CategoryId] ON [mpsi].[Product] ([CategoryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Product_OfficialCode] ON [mpsi].[Product] ([OfficialCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProductAttributeDefinition_CategoryId_Code] ON [mpsi].[ProductAttributeDefinition] ([CategoryId], [Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_ProductAttributeDefinition_UnitId] ON [mpsi].[ProductAttributeDefinition] ([UnitId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_ProductAttributeValue_AttributeId] ON [mpsi].[ProductAttributeValue] ([AttributeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_ProductCategory_Code] ON [mpsi].[ProductCategory] ([Code]) WHERE [Code] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_ProductCategory_ParentCategoryId] ON [mpsi].[ProductCategory] ([ParentCategoryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_ProductMapping_Aprobado] ON [mpsi].[ProductMapping] ([SupplierProductId]) WHERE [MappingStatus] = 2');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_ProductMapping_ProductId] ON [mpsi].[ProductMapping] ([ProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_ProductPrice_ImportBatchId] ON [mpsi].[ProductPrice] ([ImportBatchId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProductPrice_ImportRowId] ON [mpsi].[ProductPrice] ([ImportRowId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_ProductPrice_SupplierProductId_CapturedAt] ON [mpsi].[ProductPrice] ([SupplierProductId], [CapturedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_ProductPrice_SupplierUnitId] ON [mpsi].[ProductPrice] ([SupplierUnitId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProductRelationship_ProductId_RelatedProductId_RelationType] ON [mpsi].[ProductRelationship] ([ProductId], [RelatedProductId], [RelationType]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_ProductRelationship_RelatedProductId] ON [mpsi].[ProductRelationship] ([RelatedProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Supplier_Code] ON [mpsi].[Supplier] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_SupplierProduct_CategoryId] ON [mpsi].[SupplierProduct] ([CategoryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SupplierProduct_SupplierId_SupplierCode] ON [mpsi].[SupplierProduct] ([SupplierId], [SupplierCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_SupplierProduct_SupplierUnitId] ON [mpsi].[SupplierProduct] ([SupplierUnitId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_SupplierProductAttribute_AttributeId] ON [mpsi].[SupplierProductAttribute] ([AttributeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_SupplierProductHistory_ImportBatchId] ON [mpsi].[SupplierProductHistory] ([ImportBatchId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_SupplierProductHistory_SupplierProductId] ON [mpsi].[SupplierProductHistory] ([SupplierProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE UNIQUE INDEX [IX_UnitAlias_Alias] ON [mpsi].[UnitAlias] ([Alias]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_UnitAlias_UnitId] ON [mpsi].[UnitAlias] ([UnitId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_UnitConversion_Categoria] ON [mpsi].[UnitConversion] ([FromUnitId], [ToUnitId], [CategoryId]) WHERE [CategoryId] IS NOT NULL AND [IsActive] = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_UnitConversion_CategoryId] ON [mpsi].[UnitConversion] ([CategoryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_UnitConversion_Global] ON [mpsi].[UnitConversion] ([FromUnitId], [ToUnitId]) WHERE [CategoryId] IS NULL AND [ProductId] IS NULL AND [IsActive] = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_UnitConversion_ProductId] ON [mpsi].[UnitConversion] ([ProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_UnitConversion_Producto] ON [mpsi].[UnitConversion] ([FromUnitId], [ToUnitId], [ProductId]) WHERE [ProductId] IS NOT NULL AND [IsActive] = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE INDEX [IX_UnitConversion_ToUnitId] ON [mpsi].[UnitConversion] ([ToUnitId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    CREATE UNIQUE INDEX [IX_UnitOfMeasure_Code] ON [mpsi].[UnitOfMeasure] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.sequences WHERE name = N'ProductCodeSeq' AND schema_id = SCHEMA_ID(N'mpsi'))
        CREATE SEQUENCE mpsi.ProductCodeSeq AS int START WITH 1 INCREMENT BY 1;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203161901_MpsiPersistencia'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261203161901_MpsiPersistencia', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203163654_MpsiCatalogState'
)
BEGIN
    ALTER TABLE [mpsi].[CatalogState] ADD [RowVersion] rowversion NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203163654_MpsiCatalogState'
)
BEGIN
    EXEC(N'ALTER TABLE [mpsi].[CatalogState] ADD CONSTRAINT [CK_CatalogState_Unica] CHECK ([Id] = 1)');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203163654_MpsiCatalogState'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261203163654_MpsiCatalogState', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203170855_MpsiJobActivo'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_ProcessingJob_Activo] ON [mpsi].[ProcessingJob] ([JobType], [TargetId]) WHERE [Status] IN (1, 2)');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203170855_MpsiJobActivo'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261203170855_MpsiJobActivo', N'10.0.15');
END;

COMMIT;
GO

