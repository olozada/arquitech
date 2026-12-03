# MPSI — Especificación de implementación del piloto 1.4.2

> **Estado: CONGELADA.** Todo cambio de regla o de modelo se hace en una nueva versión del documento, no por interpretación durante el desarrollo. Ajustes derivados de la estructura real del repositorio (nombres, esquema, librerías) se documentan en el informe de Fase 0 y no requieren nueva versión mientras no cambien reglas de dominio.
>
> **Cuándo empieza cada fase:** Fase 0 puede empezar ya. Fases 1–4 empiezan tras aprobar el plan de Fase 0. Fase 5 espera a que el paquete de datos 1.2 pase §3.4.
>
> **Prohibido a Cursor:** completar, inferir o modificar etiquetas de GroundTruth; usar GroundTruth antes de la línea base.

| Campo | Valor |
|---|---|
| Destino | Equipo de desarrollo / Cursor |
| Stack existente | .NET 10, ASP.NET Core Web API, EF Core 10, React, SQL Server |
| Tipo de solución | Módulo integrado al software actual (monolito modular) |
| Alcance | Una empresa, un catálogo maestro, tres proveedores simulados |
| Datos de prueba | 756 filas comerciales simuladas en cuatro familias |
| Cambios vs 1.0 | Ver §18 |
| Cambios vs 1.1 | Ver §19 |
| Cambios vs 1.2 | Ver §20 |
| Cambios vs 1.3 | Ver §21 |
| Cambios vs 1.4 | Ver §22 |
| Cambios vs 1.4.1 | Ver §23 |
| Prerrequisito | Paquete de datos 1.2 con GroundTruth completo (§3.2) antes de la Fase 5 |

---

## 1. Instrucción principal para Cursor

Implementar un módulo denominado **MPSI (Master Product & Supplier Intelligence)** dentro de la solución existente.

Antes de crear archivos o modificar código:

1. Inspeccionar la solución y documentar su estructura actual (plantilla en §16).
2. Identificar convenciones de arquitectura, autenticación, autorización, manejo de errores, logging, EF Core, migraciones, UI y componentes React.
3. Reutilizar patrones y componentes existentes. No crear una segunda aplicación ni duplicar autenticación.
4. No cambiar versiones de .NET, React ni paquetes centrales sin justificarlo por escrito.
5. Proponer un plan por etapas y **esperar aprobación** si la modificación afecta módulos existentes o datos de producción.
6. Implementar primero en desarrollo con base de datos de prueba.
7. No conectar ni ejecutar migraciones contra producción.

**Sobre nombres:** los nombres de entidades, campos y endpoints de este documento son **lógicos**. Adaptar prefijos, esquema SQL (sugerido: `mpsi`), namespaces, casing y tipos a las convenciones encontradas en la Fase 0. No inventar proyectos, tablas ni patrones que no existan en el repositorio.

El piloto debe ser funcional de extremo a extremo: importar Excel → normalizar → generar candidatos → revisión humana → comparar precios. **La IA o las reglas pueden sugerir; nunca aprueban una equivalencia técnica.**

---

## 2. Objetivos y alcance

### Incluido
- Una empresa (sin multi-tenancy).
- Tres proveedores simulados: AND, NOR, OBR.
- Cuatro familias: cemento, acero, PVC, ferretería.
- 756 referencias comerciales (rango objetivo 500–1.000).
- Excel con código, descripción, unidad y precio.
- Catálogo oficial de productos, construido a partir de propuestas aprobadas.
- Importación con conservación de datos originales.
- Normalización de descripciones y unidades; extracción de atributos.
- Motor de candidatos (referencia↔referencia y referencia↔catálogo).
- Revisión, aprobación y rechazo por usuario autorizado.
- Comparador de precios con estado de comparabilidad.
- Historial de importaciones y precios.
- Auditoría de decisiones.
- Script de evaluación separado contra GroundTruth.

### Fuera de alcance
- Multiempresa / multi-tenant.
- Microservicios, Kubernetes, RabbitMQ, Redis.
- Integración con ERP, inventario, órdenes de compra o presupuestos.
- Aprobación automática basada en score.
- Vector database, embeddings y LLM (ver §8.6: solo como feature flag apagado, **no implementar en el piloto**).
- Scraping de sitios de proveedores.
- Uso de precios simulados para compras reales.

---

## 3. Paquete de datos

| Archivo | Uso |
|---|---|
| `Lista_Precios_Simulada_AND.xlsx` | Entrada comercial |
| `Lista_Precios_Simulada_NOR.xlsx` | Entrada comercial |
| `Lista_Precios_Simulada_OBR.xlsx` | Entrada comercial |
| `MPSI_Control_Piloto_Datos_Simulados.xlsx` | **Solo evaluación.** Contiene hoja oculta `GroundTruth` |

Reglas:
- **Separación física:** los tres Excel comerciales van en `data/mpsi/import/`; el archivo de control va en `data/mpsi/eval/`, fuera de cualquier ruta que lea el módulo o sus pruebas de importación. El archivo de control también tiene hojas visibles, así que ignorar hojas ocultas (§6.2) **no** basta como protección.
- El archivo de control **nunca** se carga por el importador ni se lee desde el código del módulo. Solo lo lee el script de evaluación (§12).
- Datos, proveedores, códigos y precios son ficticios. Importes en COP.

### 3.1 Estructura actual de GroundTruth (versión 1.1 de los datos)

| Columna | Descripción |
|---|---|
| `Proveedor` | AND / NOR / OBR |
| `Código proveedor` | Código de la referencia |
| `TruthProductId` | Identificador del producto verdadero |
| `Familia` | Cemento / Acero / PVC / Ferretería |
| `Producto esperado` | Nombre del producto verdadero |
| `Atributos técnicos esperados` | Atributos de identidad esperados |

Problemas detectados: 750 etiquetas frente a 756 filas comerciales (6 referencias `TRAP` sin etiqueta) y no hay tipo de relación.

### 3.2 Estructura requerida de GroundTruth (paquete de datos 1.2)

| Columna | Obligatoria | Descripción |
|---|---|---|
| `Proveedor` | Sí | |
| `Código proveedor` | Sí | |
| `TruthProductId` | Sí | **Producto maestro verdadero** al que debe vincularse la referencia. Como `Exact` y `Variant` se vinculan al mismo `Product` (§5.14), las variantes comparten `TruthProductId` |
| `RelationType` | Sí | Tipo de vínculo de esta referencia con su `TruthProductId`: `Exact` o `Variant` respecto a la referencia canónica del producto (la marcada `IsCanonical`) |
| `IsCanonical` | Sí | `true` en exactamente una referencia por `TruthProductId` |
| `RelatedTruthProductIds` | No | Pares sustitutos/compatibles: `TP-012:Substitute;TP-044:Compatible` |
| `Familia` | Sí | |
| `IsTrap` | Sí | `true` para referencias trampa |
| `TrapReason` | Si `IsTrap` | Qué pretende probar (p. ej. "parece PVC presión pero es sanitario") |
| `Producto esperado` | Sí | |
| `Atributos técnicos esperados` | Sí | Solo atributos de identidad (§5.6) |
| `Presentación esperada` | No | Peso, longitud, cantidad por empaque |

`GroupId` (propuesto en 1.2) **se elimina**: duplicaba `TruthProductId` y mezclaba identidad con agrupación de variantes. La evaluación de variantes se hace con `RelationType` (§12.3).

Reglas:
- GroundTruth debe cubrir **las 756 referencias**.
- Las 6 referencias `TRAP` se revisan una por una. No se asume que son negativas: si alguna es técnicamente equivalente a un producto existente, recibe ese `TruthProductId` y `IsTrap = true` con su razón.
- El script de evaluación falla si encuentra referencias importadas sin etiqueta.

### 3.3 Anomalías conocidas en los datos simulados

| Caso | Tratamiento |
|---|---|
| Carácter `桶` en la descripción del estuco | **Decisión: se conserva** como prueba de robustez. GroundTruth: `IsTrap = true`, `TrapReason = "carácter no latino"`, con su `TruthProductId` real. El normalizador registra `NON_LATIN_CHAR` y nunca falla |
| "calibre Spiral" en alambre recocido | **Decisión: se conserva** como trampa de atributo no interpretable. GroundTruth: `IsTrap = true`, `TrapReason = "calibre no interpretable"`. Resultado esperado del motor: `calibre = Unknown`, `CriticalCompatibility = Unknown`, nunca `Exact` |

Toda anomalía que se conserve a propósito debe quedar listada en esta tabla.

### 3.4 Validación del paquete de datos 1.2 (antes de la Fase 5)

El script `tools/mpsi-eval/validate_groundtruth` debe pasar sin errores:

1. Exactamente 756 registros etiquetados, uno por cada fila comercial.
2. Sin códigos duplicados dentro del mismo proveedor (ni en los Excel ni en GroundTruth).
3. Cada `(Proveedor, Código proveedor)` de GroundTruth existe en su Excel y viceversa.
4. Las 6 referencias `IsTrap = true` tienen `TrapReason` y `TruthProductId` asignado tras revisión individual.
5. Exactamente una referencia `IsCanonical = true` por `TruthProductId`, con `RelationType = Exact`; `RelationType` ∈ {`Exact`, `Variant`}; `RelatedTruthProductIds` apunta a ids existentes y distintos del propio.
6. El archivo de control no está dentro de `data/mpsi/import/`.

Además, revisión humana por muestreo (al menos 10 % por familia) de que cada `TruthProductId` refleja identidad técnica y no presentación.

---

## 4. Arquitectura

Mantener la arquitectura actual y agregar el módulo siguiendo convenciones del repositorio.

### 4.1 Componentes lógicos
1. **Importación Excel:** lectura, validación, mapeo de columnas, persistencia de filas originales.
2. **Normalización:** limpieza de texto, unidades, abreviaturas, extracción de atributos.
3. **Catálogo maestro:** identidad oficial, categoría, unidad, atributos.
4. **Matching:** generación, puntuación y clasificación de candidatos por corrida.
5. **Revisión humana:** aprobación, rechazo, creación de producto, auditoría.
6. **Precios:** snapshots históricos y comparación normalizada.
7. **Frontend React:** importaciones, homologación, catálogo, comparador.
8. **Evaluación (fuera del módulo):** script independiente que consume la exportación de candidatos.

### 4.2 Flujo

```
Excel → ImportBatch → ImportRow → SupplierProduct (+ DescriptionHash)
      → Normalización + SupplierProductAttribute
      → MatchRun → MatchCandidate
      → Revisión humana → ProductMapping (Approved) → Product (Active)
      → ProductPrice → Comparador
```

### 4.3 Arranque en frío del catálogo (decisión de diseño)

El catálogo maestro inicia **vacío**. Por eso el motor opera en dos modos dentro de la misma corrida:

| Modo | Cuándo | Qué compara | Resultado |
|---|---|---|---|
| **A. Referencia↔Referencia** | Siempre (dominante al inicio) | Cada `SupplierProduct` sin mapping aprobado contra referencias de **otros** proveedores de la misma categoría | Pares candidatos → `MatchCluster` → **propuesta de producto maestro** |
| **B. Referencia↔Catálogo** | Cuando existen productos `Active` | `SupplierProduct` sin mapping contra `Product` | Candidatos a mapping |

#### 4.3.1 Formación de clústeres (sin transitividad)

Un clúster **no** se forma porque A≈B y B≈C. Algoritmo:

1. Generar pares candidatos de modo A (§5.16).
2. Ordenar pares con este orden **determinista** (mismo resultado en toda corrida con los mismos datos y configuración):
   1. `FinalScore` descendente;
   2. `AttributeScore` descendente (`NULL` como el menor);
   3. `TextScore` descendente;
   4. `SupplierProductId` ascendente;
   5. `CandidateSupplierProductId` ascendente.
3. **Evaluación completa de pares:** antes de aceptar una referencia en un clúster, el motor evalúa (§8.2) su par contra **cada** miembro actual, aunque ese par no esté en el top-3 de nadie. La ausencia de un par evaluado **nunca** se interpreta como compatibilidad. Todo par evaluado se guarda en `MatchCandidate` (§5.16).
4. Agregar una referencia a un clúster solo si es compatible con **todos** los miembros actuales (clique, no cadena):
   - misma categoría hoja (regla única del piloto, §8.1);
   - `PairCompatibility ∈ {Compatible, Variant, Unknown}` contra cada miembro, calculada con `MappingRules.ValidatePairCompatibility` (§5.14). `Conflict` (crítico distinto **o** no crítico con `AllowsVariant = 0` distinto) impide la entrada. `Unknown` se admite para ayudar al revisor, pero **bloquea la aprobación** hasta resolverse (§5.16b);
   - `FinalScore` ≥ `ReviewThreshold` contra cada miembro;
   - proveedor distinto al de todos los miembros (máximo un miembro por proveedor en el piloto).
5. Si una referencia califica para dos clústeres, queda en el de mayor `MinPairScore` resultante; empate → menor `MatchClusterId` (los ids se asignan en el orden de creación, que es determinista por el paso 2). El otro se registra en `MatchClusterMember.AlternativeClusterId`.
6. Referencias sin pareja → clúster de un solo miembro (`ClusterKind = Single`), §5.16b.

Flujo de revisión:
1. El revisor ve un clúster propuesto con la matriz de compatibilidad entre miembros.
2. Acciones: aprobar el clúster completo, quitar miembros, o rechazar.
3. Al aprobar: en una sola transacción se crea `Product` (estado según §10.2), un `ProductMapping` aprobado por cada miembro aceptado y se marcan los miembros quitados como `Removed`.

La importación **nunca** inserta un `Product` directamente.

---

## 5. Modelo de dominio y base de datos

SQL Server + EF Core 10. Migraciones revisables. Esquema sugerido `mpsi`. Montos `decimal(18,4)`. Fechas `datetime2` en UTC. Enums persistidos según convención del repositorio (si no hay, `nvarchar` con `CHECK`).

### 5.1 Product
| Campo | Notas |
|---|---|
| ProductId | PK |
| OfficialCode | Único. Generado con `SEQUENCE mpsi.ProductCodeSeq` → formato `MAT-000001`. **No usar `MAX()+1`** |
| Name | |
| Description | nullable |
| CategoryId | FK |
| BaseUnitId | FK |
| Status | `Draft`, `PendingApproval`, `Active`, `Deprecated` |
| RowVersion | `rowversion` — concurrencia optimista |
| CreatedAt, CreatedBy, UpdatedAt, UpdatedBy | |

No borrar físicamente productos referenciados por historial; usar `Deprecated`.

### 5.2 ProductCategory
`CategoryId`, `ParentCategoryId` (nullable), `Name`, `Code` (nullable), `IsActive`.
Semillas: Cemento, Acero, PVC, Ferretería. Subcategorías permitidas (p. ej. PVC → Presión, Sanitario, Conduit).

### 5.3 UnitOfMeasure
`UnitId`, `Code` (UND, BULTO, BOLSA, BARRA, TUBO, KG, M, GL, ROLLO, CAJA), `Name`, `Dimension` (`Count`, `Mass`, `Length`, `Volume`, `Package`), `IsActive`.

### 5.4 UnitAlias (nuevo)
`UnitAliasId`, `Alias` (normalizado, único), `UnitId`.
Ejemplos: `und`, `un`, `unid`, `u` → UND; `bto`, `bulto` → BULTO; `mt`, `mts`, `m` → M.
Alias no reconocido → fila válida con unidad `Pendiente de homologación`.

### 5.5 UnitConversion (nuevo)
| Campo | Notas |
|---|---|
| UnitConversionId | PK |
| FromUnitId, ToUnitId | FK |
| Factor | `decimal(18,6)` > 0 |
| CategoryId | nullable — conversión válida para una categoría |
| ProductId | nullable — conversión específica de producto (p. ej. BULTO→KG = 50 para cemento 50 kg) |
| IsActive | |

Reglas:
- Conversión solo si existe fila explícita (o la inversa) **y** las dimensiones son compatibles, salvo conversiones `Package → X` que exigen `ProductId` o atributo de peso/contenido de empaque.
- Precedencia: `ProductId` > `CategoryId` > global.
- Nunca inferir una conversión no registrada.

Dirección matemática (normativa): una fila `FromUnit → ToUnit` con factor `F` significa

```
Cantidad_To = Cantidad_From × F          (ej.: TON → KG, F = 1000)
Inversa: F_inverso = 1 / F                (KG → TON = 0,001)
```
Al usar la inversa se calcula en `decimal` con 6 decimales; no se persiste la inversa.

Restricciones:
- `CHECK (FromUnitId <> ToUnitId)`, `CHECK (Factor > 0)`, `CHECK (NOT (CategoryId IS NOT NULL AND ProductId IS NOT NULL))`.
- Unicidad por alcance con índices filtrados: `(FromUnitId, ToUnitId) WHERE CategoryId IS NULL AND ProductId IS NULL AND IsActive = 1`; `(FromUnitId, ToUnitId, CategoryId) WHERE CategoryId IS NOT NULL AND IsActive = 1`; `(FromUnitId, ToUnitId, ProductId) WHERE ProductId IS NOT NULL AND IsActive = 1`.
- No puede existir activa la inversa en el mismo alcance (validación de servicio al crear; error `CONVERSION_INVERSE_EXISTS`).
- Las conversiones no se borran; se inactivan y se auditan.

### 5.5b CategoryAllowedDimension (nuevo)
`CategoryId`, `Dimension` (`Mass`, `Length`, `Volume`, `Count`, `Package`), `IsActive`. PK `(CategoryId, Dimension)`. Define qué dimensiones puede tener `Product.BaseUnitId` en esa categoría. Una subcategoría sin filas hereda las de su padre.

Seeds: Cemento → `Mass`, `Package`; Acero → `Mass`, `Length`, `Count`; PVC → `Length`, `Count`; Ferretería → `Count`, `Mass`, `Package`.

### 5.5c Cambios de reglas de catálogo
Cambiar `IsCritical`, `AllowsVariant`, `Role`, `IsEconomicInput`, `MatchingWeight` o `UnitIsIdentity`:
- incrementa `ConfigVersion` y se audita;
- dispara un job `RulesRecompute` que recalcula fingerprints y compatibilidades;
- **no** invalida automáticamente mappings aprobados: los que cambiarían de resultado quedan con advertencia `RULES_CHANGED` en una bandeja de revisión. Un cambio de regla no es un cambio de los datos del proveedor.
- Atributos, unidades y conversiones no se borran: se inactivan. No se puede inactivar una unidad usada como `BaseUnitId` de un producto activo.

### 5.6 ProductAttributeDefinition
`AttributeId`, `CategoryId`, `Code` (estable, p. ej. `DIAMETRO_PULG`), `Name`, `DataType` (`Text`, `Decimal`, `Integer`, `Boolean`), `UnitId` (nullable), `Role`, `IsCritical`, `MatchingWeight`, `AllowsVariant`, `IsEconomicInput`, `EconomicDimension`, `IsRequiredForApproval`, `AllowedValuesJson` (nullable), `IsActive`.

- `MatchingWeight`: `decimal(5,2)`, `CHECK (MatchingWeight > 0)`, por defecto `1`. Solo aplica a `Role = Identity`.
- `AllowsVariant`: bit, por defecto `0`. Solo en atributos `Identity` **no críticos**: si es `1`, una diferencia en ese atributo permite `Variant`; si es `0`, la diferencia impide vincular al mismo producto.
- `CHECK (NOT (IsCritical = 1 AND AllowsVariant = 1))`.

Pesos iniciales (se copian a `MatchRun.WeightsJson` en cada corrida):

| Familia | Atributo | Crítico | Peso | AllowsVariant |
|---|---|---|---|---|
| Cemento | tipo | Sí | 3 | — |
| Cemento | clasificación/uso | Sí | 3 | — |
| Cemento | resistencia | No | 1 | 0 |
| Acero | tipo | Sí | 3 | — |
| Acero | diámetro | Sí | 4 | — |
| Acero | grado | Sí | 2 | — |
| PVC | uso | Sí | 4 | — |
| PVC | diámetro | Sí | 4 | — |
| PVC | RDE/clase | Sí | 3 | — |
| PVC | tipo unión | No | 1 | 1 |
| Ferretería | tipo | Sí | 4 | — |
| Ferretería | medida | Sí | 4 | — |
| Ferretería | material | Sí | 2 | — |
| Ferretería | calibre | Sí | 2 | — |
| Ferretería | acabado | No | 1 | 1 |

Los atributos `Presentation` no tienen peso de matching.

**`Role`** separa identidad de presentación; el uso económico es una propiedad independiente:

| Role | Qué define | Efecto |
|---|---|---|
| `Identity` | El producto técnico | Entra en el matching. Si `IsCritical`, una contradicción bloquea `Exact` y `Variant` |
| `Presentation` | Cómo se vende (peso de empaque, longitud comercial, unidades por caja) | **No** decide identidad. Se guarda en el mapping/precio. Diferencias aquí no generan conflicto |

- `Role` ∈ {`Identity`, `Presentation`} (el valor `Economic` de versiones anteriores se elimina).
- `IsEconomicInput` (bit): el atributo aporta la cantidad neta para normalizar precio (§9.4). Normalmente es un atributo `Presentation` (peso del bulto → kg netos; longitud del tubo → m). Obligatorio para que el precio quede `Normalized`, no para aprobar el mapping.
- `EconomicDimension`: `Mass`, `Length`, `Volume`, `Count`; obligatorio si `IsEconomicInput = 1` (`CHECK`). Debe coincidir con la dimensión de `UnitId` del atributo.

Atributos iniciales (`*` = crítico de identidad):

| Familia | Identity | Presentation (`IsEconomicInput = 1`) |
|---|---|---|
| Cemento | tipo* (gris/blanco), clasificación/uso* (UG, ART, estructural), resistencia | peso empaque kg |
| Acero | tipo* (corrugada, lisa, alambre, malla), diámetro* (pulg y/o mm), grado* (60, 420) | longitud de barra m, peso por rollo kg |
| PVC | uso* (presión/sanitario/conduit/ventilación), diámetro*, RDE/clase* (presión), tipo unión | longitud de tubo m |
| Ferretería | tipo* (tornillo, puntilla, chazo…), medida*, material*, calibre*, acabado | cantidad por caja/paquete, peso kg |

`ProductCategory` agrega `UnitIsIdentity` (bit, por defecto `0`): si es `1`, la unidad comercial forma parte de la identidad para esa categoría. Por defecto, vender por bulto o por kg no cambia el producto técnico.

Regla de categoría configurable: una categoría puede promover un atributo de presentación a identidad si el negocio lo exige (p. ej. si una barra de 12 m no se considera el mismo producto que la de 6 m). Por defecto, no se promueve.

### 5.7 ProductAttributeValue
`ProductId`, `AttributeId`, `ValueText`, `ValueDecimal`, `ValueInteger`, `ValueBoolean` (nullables).
Único `(ProductId, AttributeId)`. Validar tipo contra la definición; exactamente un `Value*` no nulo.

### 5.8 Supplier
`SupplierId`, `Code` (AND/NOR/OBR, único), `Name`, `TaxId` (nullable), `IsActive`, auditoría básica.

### 5.9 SupplierProduct
Referencia comercial del proveedor, **no** el producto maestro.

| Campo | Notas |
|---|---|
| SupplierProductId | PK |
| SupplierId | FK |
| SupplierCode | |
| OriginalDescription | Nunca se sobrescribe con texto normalizado |
| NormalizedDescription | nullable |
| DescriptionHash | SHA-256 de la descripción original normalizada solo en espacios/mayúsculas |
| IdentityFingerprint | SHA-256 de una cadena canónica: descripción normalizada + **todos** los atributos `Identity` conocidos, ordenados por `Code`, cada uno como `Code:C|N:valor` (C = crítico, N = no crítico; `Unknown` como `?`) + atributos `Presentation` promovidos por categoría + unidad del proveedor **solo si** `UnitIsIdentity = true` + `NormalizationVersion` |
| ApprovalIdentityFingerprint | SHA-256 de una cadena canónica **sin descripción ni texto**: `CategoryId` + atributos `Identity` críticos + atributos `Identity` no críticos con `AllowsVariant = 0` + presentación promovida por categoría + unidad del proveedor si `UnitIsIdentity`. No incluye `NormalizationVersion`. **Decide si un mapping aprobado se invalida y si un rechazo se reconsidera** |
| VariantFingerprint | SHA-256 **sin descripción**: atributos `Identity` no críticos con `AllowsVariant = 1`. Su cambio genera revisión ligera de variante |

Solo `IdentityFingerprint` incluye la descripción (trazabilidad). Un cambio puramente textual cambia `IdentityFingerprint` pero no `ApprovalIdentityFingerprint` ni `VariantFingerprint`: no invalida mappings ni reactiva rechazos.
| PresentationFingerprint | SHA-256 de: atributos `Presentation` + unidad del proveedor |
| CategoryId | nullable FK — categoría hoja asignada |
| CategorySource | `Rule`, `Human`, `None` |
| CategoryRuleId | nullable — regla del diccionario que la asignó |
| SupplierUnitId | nullable |
| IdentityStatus | `Stable`, `IdentityChanged` |
| NormalizationVersion | versión del diccionario/reglas aplicadas |
| IsActive | |
| CreatedAt, UpdatedAt | |

**Categoría de la referencia:** se asigna con reglas deterministas del diccionario de normalización (palabras clave por categoría hoja, en orden de prioridad). Si ninguna regla aplica o aplican dos de categorías distintas → `CategoryId = NULL`, `CategorySource = None`, y la referencia va a la bandeja "Sin clasificar" (no entra al matching). El Approver la clasifica (`Human`, auditado). `CategoryId` forma parte de `ApprovalIdentityFingerprint`: cambiar la categoría de una referencia con mapping lo invalida.

Índice único `(SupplierId, SupplierCode)`. **Sin `CurrentProductId`** en el piloto: el mapping vigente se consulta en `ProductMapping` (evita desincronización).

**Regla de versionado (reimportación del mismo código).** La descripción sola no basta: puede no cambiar mientras cambia la unidad o la presentación (p. ej. "Varilla corrugada 1/2 grado 60" pasa de barra de 6 m a 12 m).

| Caso | Acción |
|---|---|
| Mismo `IdentityFingerprint` y mismo `PresentationFingerprint` | Reutilizar mapping aprobado. No generar candidatos. Solo nuevo snapshot de precio |
| Mismo `IdentityFingerprint`, distinto `PresentationFingerprint` | Conservar mapping. Guardar historial. Nuevo snapshot con la nueva presentación. Advertencia `PRESENTATION_CHANGED` en comparador e historial de precios (no comparar series sin normalizar) |
| Distinto `IdentityFingerprint` solo por texto (atributos de identidad iguales) | Actualizar descripción, guardar historial, conservar mapping, auditar |
| Cambia `ApprovalIdentityFingerprint` (crítico o no crítico con `AllowsVariant = 0` distinto, o pasa a `Unknown`) | `IdentityStatus = IdentityChanged`; mapping vigente → `Superseded`; enviar a revisión completa |
| Cambia solo `VariantFingerprint` | Conservar mapping; crear tarea de **revisión ligera**: el revisor confirma el `MappingType` (`Exact`→`Variant` o viceversa) vía `MappingRules.ValidateMappingApproval`. Mientras tanto el comparador muestra `MAPPING_UNDER_REVIEW` |

Orden de evaluación: primero `ApprovalIdentityFingerprint`, luego `VariantFingerprint`, luego `PresentationFingerprint`. `IdentityFingerprint` (completo) se usa para trazabilidad e historial, no para decidir.
| Cambia `NormalizationVersion` | Recalcular fingerprints; si solo cambia la versión y los atributos son iguales, no reabrir revisión |

### 5.10 SupplierProductHistory (nuevo)
`SupplierProductHistoryId`, `SupplierProductId`, `OriginalDescription`, `DescriptionHash`, `IdentityFingerprint`, `PresentationFingerprint`, `SupplierUnitId`, `AttributesSnapshotJson` (atributos extraídos en ese momento), `NormalizationVersion`, `ImportBatchId`, `ValidFrom`, `ValidTo`.

### 5.11 SupplierProductAttribute (nuevo)
Atributos extraídos de la referencia del proveedor. **Base de las reglas críticas y de la explicabilidad.**

| Campo | Notas |
|---|---|
| SupplierProductId, AttributeId | PK compuesta |
| ValueText / ValueDecimal / ValueInteger / ValueBoolean | nullables |
| RawFragment | fragmento de texto del que se extrajo (p. ej. `1/2"`) |
| ExtractionRule | id de la regla/regex que lo produjo |
| Confidence | 0–1 |
| IsUnknown | true si el atributo es esperado pero no se pudo extraer |
| Source | `Extracted`, `Human` |
| SetBy, SetAt | nullable — obligatorios si `Source = Human` |
| NormalizationVersion | |

Completar un atributo a mano (`Source = Human`) no modifica el texto original, queda auditado y recalcula fingerprints y la compatibilidad de los candidatos y clústeres afectados. Una reextracción posterior no sobrescribe valores `Human`.

**Reversión:** `DELETE` del valor humano restablece el último valor extraído (o `Unknown`), audita con el valor anterior, y recalcula. Si el atributo revertido sostiene un mapping aprobado y ahora queda `Unknown` o `Conflict`, el mapping pasa a `Superseded` y la referencia vuelve a revisión. La reversión exige `reason`.

### 5.12 ImportBatch
| Campo | Notas |
|---|---|
| ImportBatchId | PK |
| SupplierId | FK |
| OriginalFileName | |
| FileHash | SHA-256 |
| SheetName | hoja seleccionada |
| HeaderRowNumber | |
| ColumnMappingJson | mapeo usado |
| ImportedAt, ImportedBy | |
| Status | `Uploaded`, `Validating`, `Ready`, `Processing`, `Completed`, `Failed`, `Duplicate`, `Cancelled` |
| TotalRows, ValidRows, ErrorRows, DuplicateRows, SkippedRows | |
| ErrorSummary | nullable |
| CorrelationId | |

**Hash repetido (unicidad por proveedor):** índice `(SupplierId, FileHash)` único filtrado `WHERE Status <> 'Duplicate' AND Status <> 'Cancelled'`. El mismo archivo cargado para otro proveedor no es duplicado, pero genera advertencia `SAME_FILE_OTHER_SUPPLIER`. Por defecto se rechaza con error claro. Con `force=true` se crea el lote con `Status = Duplicate`, se guardan las filas, **pero no se generan snapshots de precio** ni candidatos.

**Concurrencia:** solo un lote en `Processing` por proveedor (validar en servicio + índice filtrado único `(SupplierId) WHERE Status = 'Processing'`).

### 5.13 ImportRow
Separar datos crudos (inmutables) de resultados de proceso.

**ImportRow (inmutable después de insertar):** `ImportRowId`, `ImportBatchId`, `RowNumber`, `RawCode`, `RawDescription`, `RawUnit`, `RawPrice`, `RawPayloadJson` (todas las columnas originales). Único `(ImportBatchId, RowNumber)`.

**ImportRowResult (mutable, nunca modifica `ImportRow`):**

| Campo | Notas |
|---|---|
| ImportRowId | PK/FK |
| ValidationStatus | `Valid`, `Invalid`, `Duplicate`, `Skipped` |
| ValidationMessage | nullable |
| OriginalParsedPrice | precio interpretado por el parser; no cambia |
| ParsedPrice | precio vigente (igual al original o corregido) |
| RequiredConfirmation | bit — **indicador histórico**: la fila necesitó intervención. No indica tarea pendiente. Nunca vuelve a `0` |
| ConfirmationStatus | `NotRequired`, `Pending`, `Confirmed`, `Corrected` — **fuente de verdad** del estado |
| ConfirmedBy, ConfirmedAt, ConfirmationReason | nullable — obligatorios si `Confirmed`/`Corrected` |
| UnitResolutionStatus | `Resolved`, `Pending` |
| ResolvedUnitId | nullable — `NULL` si `UnitResolutionStatus = Pending` |
| SupplierProductId | nullable |
| ProcessedAt | |

`CHECK`: `RequiredConfirmation = 1` ⇔ `ConfirmationStatus <> 'NotRequired'`; `ResolvedUnitId IS NULL` ⇔ `UnitResolutionStatus = 'Pending'`.

No existe una "unidad pendiente" en `UnitOfMeasure`: una unidad no reconocida es `NULL` + estado, nunca una unidad ficticia.

### 5.14 ProductMapping
| Campo | Notas |
|---|---|
| ProductMappingId | PK |
| SupplierProductId, ProductId | FK |
| MappingStatus | `Suggested`, `Approved`, `Rejected`, `Superseded` |
| MappingType | **Solo** `Exact` o `Variant` (ver abajo). Sustitutos y compatibles van a `ProductRelationship` (§5.14b) |
| PresentationJson | Presentación de esta referencia (peso, longitud, cantidad por empaque) |
| Score | nullable |
| SourceMatchCandidateId | nullable |
| DecisionSource | `Human` (único valor permitido para `Approved` en el piloto), `Rule` |
| ApprovedBy, ApprovedAt | nullable |
| Reason | nullable |
| RowVersion | `rowversion` |
| CreatedAt | |

Restricciones:
- **Índice único filtrado:** `UNIQUE (SupplierProductId) WHERE MappingStatus = 'Approved'`.
- `CHECK`: si `MappingStatus = 'Approved'` entonces `ApprovedBy`, `ApprovedAt` no nulos y `DecisionSource = 'Human'`.
- `CHECK (MappingType IN ('Exact','Variant'))`.
- Las reglas viven en un único servicio de dominio, `MappingRules`, con **dos operaciones**:

| Operación | Entrada | Resultado | Quién la usa |
|---|---|---|---|
| `ValidatePairCompatibility(refA, refB)` | dos referencias | `PairCompatibility`: `Compatible`, `Variant`, `Unknown`, `Conflict` + detalle | motor (formación de clústeres, `MatchCandidate.PairCompatibility`), aprobación de clúster (paso 1) |
| `ValidateMappingApproval(ref, product, mappingType)` | referencia, producto (existente o en construcción), tipo solicitado | OK o código de rechazo | aprobación individual (modo B), aprobación de clúster (paso 2), `create-product` |

- Ninguna ruta de aprobación puede eludir `ValidateMappingApproval`.
- Se recalcula todo en el momento de aprobar (no se usa lo guardado en el candidato).

Algoritmo común. Los pasos 1–4 son `ValidatePairCompatibility` (con un producto, se usan sus `ProductAttributeValue` como si fuera la otra referencia). `ValidateMappingApproval` agrega el paso 5:

```
1. Misma categoría hoja                         → si no: REJECT CATEGORY_MISMATCH
2. CriticalCompatibility
     Conflict                                   → REJECT CRITICAL_CONFLICT
     Unknown                                    → REJECT CRITICAL_UNKNOWN (422, lista de atributos)
3. Para cada atributo Identity no crítico evaluable en ambos lados que difiere:
     AllowsVariant = 0                          → REJECT NONCRITICAL_BLOCKING_DIFF
     AllowsVariant = 1                          → marcar "variante"
4. Tipo permitido = Variant si hay alguna marca "variante", si no Exact
5. MappingType solicitado ≠ tipo permitido      → REJECT MAPPING_TYPE_MISMATCH
                                                  (respuesta incluye el tipo permitido)
6. OK
```
Atributos no críticos ausentes o `Unknown` en algún lado no bloquean ni marcan variante; se devuelven como `missing` para que el revisor los vea.

Mapeo de resultados a `PairCompatibility`: rechazo en 1, `CRITICAL_CONFLICT` o `NONCRITICAL_BLOCKING_DIFF` → `Conflict`; `CRITICAL_UNKNOWN` → `Unknown`; paso 4 = Variant → `Variant`; paso 4 = Exact → `Compatible`.

| CriticalCompatibility | Efecto en aprobación |
|---|---|
| `Compatible` | Puede aprobarse como `Exact` o `Variant` |
| `Unknown` | Bloqueada. El revisor debe completar el atributo crítico faltante (§5.11) y se recalcula |
| `Conflict` | No puede vincularse al mismo producto. Solo crear producto distinto o registrar `ProductRelationship` |

Significado:

| MappingType | Cuándo |
|---|---|
| `Exact` | Todos los atributos de identidad críticos coinciden. La presentación puede diferir (bulto 50 kg vs 25 kg del mismo cemento) |
| `Variant` | Mismo producto técnico; difiere un atributo de identidad **no crítico** permitido por regla de categoría (p. ej. acabado) |

### 5.14b ProductRelationship (nuevo)
Relación entre **productos distintos**. Nunca une referencias al mismo `ProductId`.

| Campo | Notas |
|---|---|
| ProductRelationshipId | PK |
| ProductId | FK |
| RelatedProductId | FK |
| RelationType | `Substitute`, `Compatible` |
| IsBidirectional | Por defecto `true` para `Substitute`, `false` para `Compatible` |
| Reason | |
| ApprovedBy, ApprovedAt | |
| Status | `Active`, `Inactive` |
| CreatedAt | |

Restricciones: `CHECK (ProductId <> RelatedProductId)`; único `(ProductId, RelatedProductId, RelationType)`; si `IsBidirectional`, guardar con `ProductId < RelatedProductId`.

El comparador **nunca** usa `ProductRelationship` para calcular el precio mínimo; solo muestra "alternativas sustitutas" en una sección separada.

### 5.15 MatchRun (nuevo)
`MatchRunId`, `StartedAt`, `CompletedAt`, `TriggeredBy`, `Scope` (lote, proveedor, completo), `ConfigVersion`, `NormalizationVersion`, `ThresholdsJson`, `WeightsJson`, `Status` (`Running`, `Completed`, `Failed`).
Permite reproducir la línea base y comparar calibraciones.
Índice único filtrado `WHERE Status = 'Running'`: una sola corrida activa.

### 5.16 MatchCandidate
| Campo | Notas |
|---|---|
| MatchCandidateId | PK |
| MatchRunId | FK |
| SupplierProductId | referencia evaluada |
| CandidateProductId | nullable — modo B |
| CandidateSupplierProductId | nullable — modo A |
| MatchClusterId | nullable — FK a `MatchCluster` (§5.16b) |
| RankFromSource | 1..N — posición de este candidato en la lista de `SupplierProductId` |
| RankFromCandidate | nullable, solo modo A — posición de `SupplierProductId` en la lista de `CandidateSupplierProductId` |
| TextScore | 0–100 |
| AttributeScore | 0–100, nullable |
| FinalScore | 0–100 |
| CriticalCompatibility | `Compatible`, `Conflict`, `Unknown` — solo atributos críticos; alimenta el score (§8.2) |
| PairCompatibility | `Compatible`, `Variant`, `Unknown`, `Conflict` — resultado de `ValidatePairCompatibility` (modo A) o equivalente contra el producto (modo B); decide formación de clústeres y `SuggestedRelation` |
| SuggestedRelation | `Exact`, `Variant`, `Substitute`, `Compatible`, `None` (los dos intermedios se materializan en `ProductRelationship`, no en `ProductMapping`) |
| ConfidenceBand | `High`, `Review`, `Low` |
| ExplanationJson | ver §8.5 |
| Status | `Pending`, `Accepted`, `Rejected`, `Expired`, `Suppressed` |
| GeneratedAt | |

Restricciones (un único índice con columnas nulas no garantiza unicidad útil; se usan dos índices filtrados):
- `CHECK`: exactamente uno de `CandidateProductId` / `CandidateSupplierProductId` no nulo.
- `CHECK (CandidateSupplierProductId IS NULL OR CandidateSupplierProductId > SupplierProductId)` — pares de modo A **canónicos**: impide la autoreferencia y el mismo par en sentido inverso. El servicio ordena los ids antes de insertar.
- Índice único filtrado modo B: `(MatchRunId, SupplierProductId, CandidateProductId) WHERE CandidateProductId IS NOT NULL`.
- Índice único filtrado modo A: `(MatchRunId, SupplierProductId, CandidateSupplierProductId) WHERE CandidateSupplierProductId IS NOT NULL`.
- Modo A no compara referencias del **mismo proveedor** (validar en servicio; si en el futuro se buscan duplicados internos, será un modo distinto con su propia bandera).
- **Pares almacenados ≠ candidatos de bandeja.** Se almacena todo par evaluado: los del top-N de cualquiera de los dos lados (N = `MaxStoredPerSide`, por defecto 10) **y** los evaluados para construir clústeres (§4.3.1 paso 3). Columnas adicionales: `EvaluationReason` (`TopN`, `ClusterCheck`) y `InboxVisibleFromSource` / `InboxVisibleFromCandidate` (bit: el par está en el top-3 de ese lado).
- **Universo de ranking:** para cada referencia, el motor puntúa contra **todas** las referencias de otros proveedores en la misma categoría hoja (en el piloto, ≤ 756 filas: factible). El ranking se calcula sobre ese universo completo, **antes** de aplicar límites de almacenamiento y antes de la fase de clústeres. Los pares `ClusterCheck` conservan su ranking real (normalmente > N) y nunca alteran el ranking de bandeja.
- **Asignación canónica:** al insertar, `SupplierProductId = min(x, y)` y `CandidateSupplierProductId = max(x, y)`. Entonces `RankFromSource` = posición de `max` en la lista de `min`; `RankFromCandidate` = posición de `min` en la lista de `max`. El servicio de inserción es el único que hace esta asignación.
- **Presentación en la API:** `GET /matching/{supplierProductId}` devuelve hasta 3 candidatos **desde la perspectiva de esa referencia**: une los pares donde aparece como origen (`RankFromSource ≤ 3`) y como candidato (`RankFromCandidate ≤ 3`), invierte el par para mostrarlo con la referencia consultada como "recibida" y ordena por el ranking del lado correspondiente.
- Las métricas Recall@3 y Precision@1 (§12.3) usan el ranking del lado evaluado.
- Al iniciar una nueva corrida, los `Pending` de corridas anteriores para el mismo alcance pasan a `Expired`.

### 5.16b MatchCluster y MatchClusterMember (nuevos)

**MatchCluster**

| Campo | Notas |
|---|---|
| MatchClusterId | PK |
| MatchRunId | FK |
| CategoryId | FK — categoría hoja común |
| ProposedName | Nombre sugerido para el producto |
| ProposedAttributesJson | Atributos de identidad propuestos según el algoritmo de consenso (abajo) |
| ClusterKind | `Single` (1 miembro), `Multi` (≥ 2) |
| MinPairScore | Menor `FinalScore` entre pares de miembros. `NULL` si `Single` |
| CompatibilityMatrixJson | Snapshot de la matriz completa (par, `FinalScore`, `CriticalCompatibility`, `MatchCandidateId`) usada al construir; se recalcula y se vuelve a guardar al aprobar |
| Status | `Pending`, `Approved`, `Rejected`, `Expired` |
| ResultProductId | nullable — producto creado o vinculado al aprobar |
| ReviewedBy, ReviewedAt | nullable |
| RowVersion | `rowversion` |

**MatchClusterMember**

| Campo | Notas |
|---|---|
| MatchClusterId, SupplierProductId | PK compuesta |
| SupplierId | Redundante para la restricción |
| MemberStatus | `Proposed`, `Accepted`, `Removed` |
| AlternativeClusterId | nullable FK a `MatchCluster` — otro clúster de la misma corrida donde la referencia también era compatible. Solo informativo: la UI lo muestra como "también compatible con clúster X". Si el revisor quita la referencia de su clúster, puede abrir el alternativo; la siguiente corrida reconsidera la asignación |
| IsOpen | bit — `1` mientras el clúster está `Pending`. Se pone en `0` en la misma transacción que cambia el estado del clúster |

Restricciones:
- Único `(MatchClusterId, SupplierId)` — máximo un miembro por proveedor.
- Índice único filtrado `(SupplierProductId) WHERE IsOpen = 1`: una referencia no puede estar en dos clústeres abiertos. Lo garantiza la base de datos, no el servicio.
- Todos los miembros deben ser de la misma `CategoryId` del clúster.
- Cada par de miembros debe tener un `MatchCandidate` evaluado (`EvaluationReason` `TopN` o `ClusterCheck`) con `PairCompatibility ≠ Conflict`. Si falta un par, el clúster es inválido: el motor lo evalúa o no forma el clúster.

**Clúster `Single`:** `MinPairScore = NULL`, `CompatibilityMatrixJson = []`, `ProposedAttributesJson` = atributos extraídos de la única referencia con el mismo formato de consenso. Se revisa en la vista de clúster con un solo miembro; se aprueba por el endpoint de clúster con un `members[]` de un elemento (`mappingType = Exact` obligatorio). El validador compara la referencia con los atributos del producto a crear. Equivale funcionalmente a `create-product`; si la referencia se aprueba por `create-product`, el clúster `Single` pasa a `Expired`.

**Algoritmo de consenso de atributos** (por atributo `Identity`, sobre miembros no `Removed`). El motor **nunca** completa un valor por inferencia:

| Situación entre miembros | `status` propuesto | `value` |
|---|---|---|
| Todos conocidos e iguales | `Agreed` | el valor |
| Conocidos iguales + algunos `Unknown`/ausentes | `PartiallyUnknown` | el valor conocido, **requiere confirmación** del revisor |
| Conocidos distintos, atributo no crítico con `AllowsVariant = 1` | `Varies` | `null`; el revisor elige o deja vacío |
| Conocidos distintos en cualquier otro caso | `Conflict` | `null`. No debe ocurrir: la formación ya excluye esas diferencias. Si ocurre, es un defecto del motor: se registra `CLUSTER_INVARIANT_VIOLATION` y el clúster no puede aprobarse |
| Ninguno conocido | `Unknown` | `null` |

Formato: `[{ "attributeId": 20, "status": "PartiallyUnknown", "value": "soldada", "knownIn": [101,205], "unknownIn": [330] }]`.
En la aprobación, `attributes` del DTO es la decisión del revisor; valores `PartiallyUnknown` solo se aceptan si vienen explícitos en el DTO. Después se aplican los pasos 1 y 2 de las reglas de aprobación.

Reglas de aprobación del clúster:
- Paso 1: `ValidatePairCompatibility` entre **cada** par de miembros `Accepted`, recalculada en ese momento: ningún par puede ser `Conflict` ni `Unknown`.
- Paso 2: `ValidateMappingApproval` de cada miembro contra el producto resultante (con los atributos decididos por el revisor) y el `mappingType` indicado para ese miembro.
- Si algún par es `Unknown`, la aprobación responde `422` con la lista de atributos críticos a completar. El revisor puede completarlos (§5.11) o quitar el miembro.
- Si algún par es `Conflict`, uno de los dos debe quedar `Removed`.
- El tipo de cada mapping resultante (`Exact`/`Variant`) se indica por miembro en la solicitud.

Concurrencia:
- Solo una `MatchRun` en estado `Running` a la vez (índice único filtrado sobre `MatchRun WHERE Status = 'Running'`). La generación de clústeres ocurre dentro de la corrida.
- La aprobación usa `MatchCluster.RowVersion`; si cambió, `409`.
- Si un miembro ya tiene mapping `Approved` (aprobado individualmente entre tanto), el índice filtrado de `ProductMapping` hace fallar la transacción → `409` con el miembro en conflicto.
- Aprobar o rechazar una referencia individualmente marca su membresía abierta como `Removed`, `IsOpen = 0`, y el clúster queda con advertencia `MEMBER_CHANGED` para revisión.

Aprobación transaccional del clúster: crear `Product` + atributos de identidad, crear `ProductMapping` aprobado por miembro `Accepted`, marcar `Removed` los quitados, marcar candidatos relacionados `Accepted`/`Expired`, `MatchCluster.Status = Approved`, auditar. Cualquier fallo revierte todo.

### 5.17 MatchRejection (nuevo)
| Campo | Notas |
|---|---|
| MatchRejectionId | PK |
| SupplierProductId | FK |
| TargetProductId | nullable, FK a `Product` |
| TargetSupplierProductId | nullable, FK a `SupplierProduct` |
| SourceApprovalFingerprint | `ApprovalIdentityFingerprint` de la referencia al momento del rechazo |
| TargetApprovalFingerprint | modo A: `ApprovalIdentityFingerprint` de la referencia destino; modo B: fingerprint equivalente calculado con los `ProductAttributeValue` del producto destino (misma fórmula) |
| NormalizationVersion | |
| RejectedBy, RejectedAt, Reason | |

Restricciones: `CHECK` exactamente uno de los dos `Target*` no nulo; en modo A guardar el par canónico (`SupplierProductId < TargetSupplierProductId`); índices filtrados `(SupplierProductId, TargetProductId) WHERE TargetProductId IS NOT NULL` y `(SupplierProductId, TargetSupplierProductId) WHERE TargetSupplierProductId IS NOT NULL`.

Un candidato idéntico a un rechazo previo se marca `Suppressed` y no aparece en bandeja, **salvo** que cambie el `ApprovalIdentityFingerprint` de cualquiera de los dos lados (se muestra como "reconsideración").

Toda consulta, inserción o verificación de rechazo en modo A normaliza el par a `(min, max)` con el mismo servicio de §5.16, sin importar desde qué referencia se origine.

### 5.18 ProductPrice
| Campo | Notas |
|---|---|
| ProductPriceId | PK |
| SupplierProductId | FK |
| ImportBatchId | FK |
| ImportRowId | FK — trazabilidad a fila |
| RawUnitPrice | `decimal(18,4)` |
| CurrencyCode | `COP` |
| RawUnitText | texto de unidad tal como llegó |
| SupplierUnitId | nullable FK — `NULL` si la unidad está pendiente |
| PriceConfirmationStatus | `NotRequired`, `Confirmed`, `Corrected` |
| PackageQuantity | nullable |
| TaxIncluded | nullable (desconocido = null) |
| TaxRate | nullable |
| FreightAmount | nullable — sin IVA |
| FreightBasis | nullable — `PerPurchaseUnit`, `PerOrder`, `PerBaseUnit` |
| FreightReferenceQuantity | nullable — unidades de compra del pedido de referencia; obligatorio si `FreightBasis = PerOrder` |
| EffectiveDate | nullable |
| CapturedAt | |
| NormalizedUnitPrice | nullable |
| NormalizedUnitId | nullable — **unidad del precio normalizado** |
| NetQuantity | nullable — cantidad neta en `NormalizedUnitId` por unidad de compra (p. ej. 50 para bulto de 50 kg) |
| PresentationFingerprint | presentación vigente al capturar el precio |
| NormalizationStatus | `Normalized`, `NotConvertible`, `PendingUnit`, `MissingEconomicAttribute`, `NotMapped` |

Inmutabilidad:
- **Columnas crudas inmutables:** `RawUnitPrice`, `RawUnitText`, `CurrencyCode`, `ImportBatchId`, `ImportRowId`, `CapturedAt`, `PriceConfirmationStatus`.
- **Columnas derivadas recalculables:** `SupplierUnitId`, `NetQuantity`, `NormalizedUnitId`, `NormalizedUnitPrice`, `NormalizationStatus`, más `NormalizedAt` y `NormalizationVersion`. Se recalculan cuando se resuelve una unidad pendiente, se agrega una conversión o cambia la versión del normalizador. Cada recálculo se audita.
- `CHECK`: `SupplierUnitId IS NULL` ⇒ `NormalizationStatus = 'PendingUnit'`.
- Cada importación válida (no `Duplicate`) crea snapshots nuevos. Nunca se borra un precio histórico.
- **Un snapshot por fila:** índice único `ProductPrice(ImportRowId)`. Crear un snapshot es idempotente: si ya existe para esa fila, se devuelve el existente.
- Confirmar/corregir un precio es transaccional e idempotente: si `ConfirmationStatus` ya es `Confirmed`/`Corrected` y el valor enviado es el mismo, responde `200` con el snapshot existente; si el valor es distinto, `409` (una corrección posterior requiere `CatalogAdmin` y se audita como corrección de corrección, sin nuevo snapshot: se registra en `AuditEvent` y se marca el snapshot con `PRICE_DISPUTED`).

Validaciones de impuestos y flete (`CHECK` + servicio):
- `TaxRate IS NULL OR (TaxRate >= 0 AND TaxRate < 1)`.
- `TaxIncluded = 1` ⇒ `TaxRate IS NOT NULL`.
- `FreightBasis IS NOT NULL` ⇔ `FreightAmount IS NOT NULL`.
- `FreightAmount IS NULL OR FreightAmount >= 0`; expresado en `CurrencyCode` del precio.
- `FreightBasis = 'PerOrder'` ⇒ `FreightReferenceQuantity > 0`.

Resolver una unidad pendiente: el CatalogAdmin crea el `UnitAlias`; un job reprocesa las filas `Pending` con ese texto, actualiza `ImportRowResult`, `SupplierProduct.SupplierUnitId` y las columnas derivadas de `ProductPrice`.

### 5.19 AuditEvent
`AuditEventId`, `EntityType`, `EntityId`, `Action`, `OldValueJson`, `NewValueJson`, `UserId`, `CreatedAt`, `CorrelationId`.
Acciones mínimas auditadas: aprobación/rechazo de mapping, creación/activación/deprecación de producto, cambio de identidad de referencia, importación forzada, cambio de configuración de matching.
Si la solución ya tiene un mecanismo de auditoría, **reutilizarlo** y documentar la decisión.

### 5.20 Integridad y seguridad
- FK en todas las relaciones; sin borrado en cascada sobre historial.
- Índices: `SupplierCode`, `OfficialCode`, `CategoryId`, `ImportBatchId`, `SupplierProductId`, `(SupplierProductId, CapturedAt)` en precios, `(MatchRunId, Status)` en candidatos.
- Transacción única para: aprobar mapping + marcar anteriores `Superseded` + aceptar candidato + expirar candidatos hermanos + auditar.
- Concurrencia optimista con `RowVersion`; conflicto → HTTP 409.
- Validar autorización en endpoints de escritura (§10.1).
- No confiar en ids del frontend sin validar existencia y relación (p. ej. que el candidato pertenezca a la referencia).
- Sin secretos en código fuente. No registrar contenido completo de archivos ni payloads en logs.

---

## 6. Importador Excel

ClosedXML (o la librería ya adoptada por el proyecto).

### 6.1 Validaciones de archivo
- Solo `.xlsx`. Tamaño máximo configurable (por defecto 10 MB).
- Validar firma del archivo, no solo extensión.
- Máximo de filas configurable (por defecto 20.000).
- Máximo 20 hojas y 200 columnas por hoja.
- Tamaño descomprimido máximo 100 MB y relación de compresión máxima 100:1 (inspeccionar las entradas del ZIP **antes** de abrir con ClosedXML). Rechazar entradas con rutas anómalas o XML con DTD/entidades externas.
- Tiempo máximo de lectura 60 s y de procesamiento por lote 10 min (configurables); al exceder → `Failed` con `TIMEOUT`.
- Archivo corrupto o no abrible → `400` con mensaje claro, sin traza interna.
- **Fórmulas:** se lee el valor calculado en caché; nunca se evalúan. Celda con fórmula sin valor en caché → fila `Invalid` (`FORMULA_WITHOUT_VALUE`). Celdas con fórmula se marcan `FORMULA_CELL` en el reporte.
- `SupplierId` del lote se fija al crear y es inmutable; las operaciones sobre filas validan que la fila pertenezca al lote y el lote al proveedor, sin usar datos del cliente.
- El archivo original se guarda fuera de la base de datos (almacenamiento ya usado por la solución) con su hash; nunca en logs.

### 6.2 Flujo
1. Usuario selecciona proveedor y archivo.
2. API valida archivo (§6.1) y calcula SHA-256.
3. Si el hash existe → respuesta `409` con id del lote previo; el usuario puede reintentar con `force=true` (§5.12).
4. Listar **solo hojas visibles**; el usuario elige una (si hay una sola, se preselecciona).
5. Detectar fila de encabezado: primera fila dentro de las primeras 20 con ≥ 3 celdas de texto no vacías; el usuario puede corregirla.
6. Previsualizar 20 filas y sugerir mapeo por sinónimos de encabezado (`código|cod|ref|referencia`, `descripción|desc|producto`, `unidad|und|um`, `precio|valor|vlr`).
7. Usuario confirma mapeo a: Código, Descripción, Unidad, Precio (obligatorios) y, opcionalmente, GTIN, Marca, Referencia fabricante.
8. Columnas no mapeadas → `RawPayloadJson`.
9. Validar filas (§6.3).
10. Guardar `ImportBatch`, `ImportRow`, `ImportRowResult`.
11. Procesar en `BackgroundService` con cola persistida en SQL Server (§6.6).
12. Crear/actualizar `SupplierProduct` según la regla de versionado (§5.9).
13. Generar snapshots de precio.
14. Lanzar normalización y una `MatchRun` con alcance del lote.

### 6.3 Validación de filas
| Regla | Resultado |
|---|---|
| Fila totalmente vacía | `Skipped` |
| Código o descripción vacíos | `Invalid` |
| Precio no numérico o negativo | `Invalid` |
| Precio = 0 | `Valid` con advertencia |
| Código repetido en el archivo | primera ocurrencia `Valid`, siguientes `Duplicate` |
| Unidad no reconocida | `Valid`, unidad `PendingUnit` |

### 6.4 Parseo de precios (cultura es-CO)
Soportar y probar:
- `1234567` → 1234567
- `1.234.567` → 1234567
- `$ 1.234.567` → 1234567
- `1.234.567,50` → 1234567.50
- `1234567.5` (celda numérica nativa de Excel) → 1234567.5
- Celdas numéricas de Excel se leen como número, no como texto formateado.
- Ambiguo (p. ej. `1.234` en celda de texto) → interpretar como miles en es-CO, `RequiredConfirmation = 1`, `ConfirmationStatus = Pending`, advertencia `AMBIGUOUS_DECIMAL`.
- **No se crea `ProductPrice`** para filas `Pending`. Al confirmar (`Confirmed`) o corregir (`Corrected`, nuevo valor en `ParsedPrice`, `OriginalParsedPrice` intacto) se crea el snapshot con `CapturedAt` del lote y `PriceConfirmationStatus` copiado. Así el comparador nunca ve un precio sin confirmar y el historial sigue siendo inmutable.
- Cadena de valores (normativa):

| Dónde | Qué contiene |
|---|---|
| `ImportRow.RawPrice` | Texto/valor original del Excel. Inmutable |
| `ImportRowResult.OriginalParsedPrice` | Interpretación inicial del parser. Inmutable |
| `ImportRowResult.ParsedPrice` | Valor vigente: igual al original si `Confirmed`/`NotRequired`; el corregido si `Corrected` |
| `ProductPrice.RawUnitPrice` | Copia de `ParsedPrice` al crear el snapshot. Es el precio que usa el comparador. Inmutable |
| `ProductPrice.PriceConfirmationStatus` | `NotRequired`, `Confirmed` o `Corrected` |

El valor original siempre es recuperable por `ProductPrice.ImportRowId` → `ImportRow` / `ImportRowResult`.

### 6.5 Reporte de importación
Totales y detalle de filas `Valid`, `Invalid`, `Duplicate`, `Skipped`, con número de fila y mensaje. Exportable a CSV.

---

### 6.6 Procesamiento en segundo plano y recuperación

Entidad `ProcessingJob` (reutilizar el mecanismo de jobs de la solución si existe):

| Campo | Notas |
|---|---|
| ProcessingJobId | PK |
| JobType | `ImportBatch`, `MatchRun`, `UnitReprocess` |
| TargetId | id del lote/corrida |
| Status | `Queued`, `Running`, `Succeeded`, `FailedRetryable`, `FailedFatal` |
| Attempts, MaxAttempts | por defecto `MaxAttempts = 3` |
| NextAttemptAt | nullable — no antes de esta fecha (UTC) puede tomarse el job |
| LockedBy | identificador de instancia/trabajador |
| LockedAt, LeaseExpiresAt | lease de 10 min, renovado durante el trabajo |
| LastError | resumen sin datos sensibles |
| CreatedAt, CompletedAt | |

Reglas:
- Job **elegible** = (`Status = 'Queued'` y (`NextAttemptAt IS NULL` o `NextAttemptAt <= now`)) **o** (`Status = 'Running'` y `LeaseExpiresAt < now`). Se toma con `UPDATE TOP(1) ... OUTPUT` atómico (`WITH (UPDLOCK, READPAST, ROWLOCK)`), que incrementa `Attempts` y fija `LockedBy`, `LockedAt`, `LeaseExpiresAt`.
- Índice `(Status, NextAttemptAt)`.
- Al iniciar la aplicación: los jobs `Running` con lease vencido pasan a `Queued` si `Attempts < MaxAttempts`; si no, `FailedFatal`.
- Errores de validación de datos → `FailedFatal` (no reintentar). Errores de infraestructura (timeout SQL, deadlock) → si `Attempts < MaxAttempts`: `Status = 'Queued'`, `NextAttemptAt = now + backoff(Attempts)` con backoff 30 s, 2 min, 10 min, y `LastError`; si no: `FailedFatal`. `FailedRetryable` queda como estado histórico de auditoría del intento, no como estado de espera: el job reintentable siempre vuelve a `Queued` con `NextAttemptAt`.
- Reintento manual (CatalogAdmin) de un `FailedFatal`: `Queued`, `Attempts = 0`, `NextAttemptAt = NULL`, auditado.
- **Idempotencia:** el reproceso de un lote no duplica nada gracias a: único `(SupplierId, SupplierCode)`, único `ProductPrice(ImportRowId)`, únicos de `MatchCandidate`, único `(ImportBatchId, RowNumber)`. El procesamiento avanza por filas en bloques con commit por bloque y es reanudable.
- El estado del `ImportBatch`/`MatchRun` refleja el del job.

## 7. Normalización y extracción técnica

Reglas deterministas en C#. Diccionarios en un **archivo JSON versionado en el repositorio** (`mpsi-normalization.v{N}.json`); la versión se registra en `NormalizationVersion`.

### 7.1 Texto
- Minúsculas; quitar tildes solo para la forma de búsqueda.
- Normalizar espacios, puntuación y separadores (`x`, `*`, `X` en medidas).
- Mantener números, fracciones y unidades.
- Expandir abreviaturas del diccionario (`tub` → tubo, `cem` → cemento, `var` → varilla, `torn` → tornillo, `galv` → galvanizado, `pvc-p` → pvc presión, etc.).
- Normalizar variantes de unidad (`pulg`, `in`, `"`, `''` → pulg; `mm`, `cm`, `m`, `mt`, `mts`; `kg`, `kgs`, `k`).
- Conservar siempre el texto original.
- Caracteres fuera de los rangos latinos (p. ej. `桶`): conservar en el original, eliminar de la forma de búsqueda y registrar advertencia `NON_LATIN_CHAR`. Nunca fallar.
- Valores no interpretables para un atributo (p. ej. "calibre Spiral") → atributo `Unknown` con `RawFragment` guardado.

### 7.2 Medidas
- Fracciones: `1/2"`, `1 1/2"`, `1-1/2"` → valor decimal **y** literal original.
- Convertir pulgadas↔mm solo si la equivalencia es nominal y está en tabla (p. ej. varilla 1/2" ↔ 12.7 mm ↔ No. 4). Si no hay tabla, conservar ambos sin convertir.
- Empaques: `x 50 kg`, `bto 50kg`, `caja x 100`, `rollo x 50 m` → atributo de presentación.

### 7.3 Atributos
- Extraer a `SupplierProductAttribute` con `RawFragment`, `ExtractionRule` y `Confidence`.
- No asumir atributos críticos desde palabras ambiguas. Si un atributo crítico no se puede extraer → `IsUnknown = true`.
- Un atributo de identidad crítico desconocido deja `CriticalCompatibility = Unknown` e impide `SuggestedRelation = Exact`.
- Clasificar cada atributo extraído según su `Role` (§5.6); los de `Presentation` no participan en `CriticalCompatibility`.

---

## 8. Motor de homologación

### 8.1 Estrategia por capas
1. **Identificador fuerte** (§8.1.1). En los datos simulados del piloto probablemente no existe; la capa queda implementada y probada, e inactiva si no hay datos.
2. **Bloqueo por categoría (regla única del piloto):** solo se comparan referencias con la **misma categoría hoja** (`SupplierProduct.CategoryId`). Referencias sin categoría no entran al matching (§5.9). Las subcategorías compatibles quedan fuera del piloto.
3. **Atributos críticos:** coincidencia, faltante o contradicción.
4. **Similitud textual:** FuzzySharp sobre la forma de búsqueda de la descripción (minúsculas, sin tildes, abreviaturas expandidas, sin advertencias), fórmula en §8.2.
5. **Embeddings/LLM:** fuera del piloto (§8.6).

#### 8.1.1 Identificadores fuertes (normativo)

Entidad `SupplierProductIdentifier`: `SupplierProductId`, `Type` (`GTIN`, `MPN`), `Value` (normalizado), `Brand` (normalizado, obligatorio para `MPN`), `SourceColumn`, `IsValid`, `ValidationMessage`. Único `(SupplierProductId, Type)`.

- **Extracción:** solo de columnas mapeadas explícitamente en la importación (`GTIN`, `Marca`, `Referencia fabricante`, opcionales en §6.2). Nunca se extraen de la descripción.
- **Normalización:** GTIN → solo dígitos, longitud 8/12/13/14, relleno a 14 con ceros a la izquierda. MPN → mayúsculas, sin espacios ni guiones; `Brand` en mayúsculas sin tildes.
- **Confiabilidad:** GTIN válido solo si pasa el dígito de control; inválido → `IsValid = 0`, no se usa. MPN solo es identificador fuerte si `Brand` coincide en ambos lados.
- **Efecto:** coincidencia válida → el par se evalúa y almacena siempre (aunque quede fuera del top-N), `ExplanationJson.strongIdMatch = true`, y la banda sube a `High` **solo si** `PairCompatibility ∈ {Compatible, Variant}`.
- **Nunca anula reglas técnicas:** si hay coincidencia de identificador y `PairCompatibility = Conflict`, el par queda `Conflict`, banda `Review` y advertencia `ID_ATTRIBUTE_CONTRADICTION`. Si es `Unknown`, sigue bloqueando la aprobación.
- Un identificador nunca aprueba nada por sí solo en el piloto.

### 8.2 Fórmula de score (configurable, versionada en `MatchRun`)

```
TextScore = round(0,6 × Fuzz.TokenSetRatio(a, b) + 0,4 × Fuzz.TokenSortRatio(a, b), 2)
           (0–100; a y b = forma de búsqueda; pesos en Mpsi:Matching:TextWeights)

Solo atributos con Role = Identity.
Evaluable  = presente y conocido en ambos lados.
Peso       = ProductAttributeDefinition.MatchingWeight (1 si no está configurado).
Atributo presente en un solo lado o Unknown en alguno:
  - no entra al numerador ni al denominador (no penaliza);
  - no cuenta como coincidencia;
  - se registra en ExplanationJson.missing.

AttributeScore = 100 × (Σ peso atributos coincidentes) / (Σ peso atributos evaluables)
FinalScore     = wText × TextScore + wAttr × AttributeScore
                 (por defecto wText = 0.4, wAttr = 0.6)

CriticalCompatibility:
  Conflict  si algún crítico evaluable difiere
  Unknown   si ningún crítico difiere pero alguno no es evaluable
  Compatible si todos los críticos son evaluables y coinciden

Si CriticalCompatibility = Conflict → FinalScore = min(FinalScore, 74)   (nunca High/Review)
Si CriticalCompatibility = Unknown  → FinalScore = min(FinalScore, 94)   (nunca High)

Sin atributos evaluables (denominador = 0):
  AttributeScore = null
  FinalScore     = min(TextScore, 74)
  CriticalCompatibility = Unknown
  ExplanationJson.reason incluye "NO_EVALUABLE_ATTRIBUTES"
```

La comparación de atributos de identidad no penaliza diferencias de presentación (bulto 50 kg vs 25 kg; tubo 3 m vs 6 m).

Bandas iniciales (calibrables **después** de la línea base):

| Banda | FinalScore | Uso |
|---|---|---|
| High | ≥ 95 | Revisión prioritaria |
| Review | 75–94 | Revisión normal |
| Low | < 75 | Solo visible bajo filtro |

Máximo 3 candidatos por referencia (`Rank` 1..3).

### 8.3 Tipo de relación sugerido
| Relación | Condición mínima | Se materializa en |
|---|---|---|
| Exact | Críticos `Compatible` y **ningún** atributo de identidad no crítico evaluable difiere. Faltantes no críticos se permiten (quedan en `missing`). La presentación puede diferir | `ProductMapping` al mismo producto |
| Variant | Críticos `Compatible`; al menos un no crítico evaluable difiere y **todos** los que difieren tienen `AllowsVariant = 1` | `ProductMapping` al mismo producto |
| None | Críticos `Compatible` pero algún no crítico con `AllowsVariant = 0` difiere, o críticos `Conflict`/`Unknown` | Producto distinto o revisión |
| Substitute | Misma función; algún crítico distinto pero aceptable por regla expresa de categoría | `ProductRelationship` entre productos distintos |
| Compatible | Relacionado/complementario, no intercambiable | `ProductRelationship` entre productos distintos |

Presentación comercial diferente **no** implica producto distinto ni es una "variante": es el mismo producto con otra presentación, registrada en `ProductMapping.PresentationJson` y en el precio. En el piloto, el motor sugiere `Substitute`/`Compatible` solo si existe una regla de categoría que lo defina; si no, sugiere `None`.

### 8.4 Reglas duras
- Contradicción en atributo crítico bloquea `Exact`.
- Categorías incompatibles no se comparan.
- Producto inexistente → propuesta de producto nuevo; nunca publicación directa.
- Score textual solo nunca autoriza aprobación.
- En el piloto toda aprobación es humana.

### 8.5 ExplanationJson (contrato)
```json
{
  "textScore": 88.5,
  "attributeScore": 100,
  "criticalCompatibility": "Compatible",
  "presentationDiffs": [{"attr": "PESO_EMPAQUE_KG", "a": 50, "b": 25}],
  "matched":    [{"attr": "DIAMETRO_PULG", "a": "1/2", "b": "0.5"}],
  "missing":    [{"attr": "RDE", "side": "b"}],
  "conflicts":  [{"attr": "USO", "a": "presion", "b": "sanitario", "critical": true}],
  "suggestedRelation": "Exact",
  "reason": "Coinciden diámetro y uso; difiere presentación",
  "rulesApplied": ["PVC.USO.CRITICAL", "UNIT.PACKAGE.SEPARATE"]
}
```

### 8.6 Futuro (no implementar ahora)
- Embeddings/LLM detrás de un feature flag `Mpsi:Matching:SemanticEnabled = false`; solo para sugerir y explicar.
- Aprobación automática solo con identificador fuerte **o** críticos completos compatibles, precisión medida ≥ meta por categoría y regla expresa.

---

## 9. Comparador de precios

Se compara solo entre referencias con mapping `Approved` (`Exact` o `Variant`) al mismo `Product`. Las relaciones de `ProductRelationship` nunca entran al cálculo.

### 9.1 Dos niveles de comparabilidad

Los Excel del piloto solo traen código, descripción, unidad y precio; no hay IVA ni flete. Por eso se separan dos niveles:

| Campo | Valores | Condición |
|---|---|---|
| `TechnicalComparability` | `Comparable`, `NotComparable` | `Comparable` si: mapping aprobado al mismo producto, precio `Normalized` (unidad convertible y `NetQuantity` conocida), precio confirmado (§6.4) |
| `CommercialComparability` | `Comparable`, `Unknown`, `NotComparable` | `Comparable` si además IVA y flete están normalizados; `Unknown` si faltan; `NotComparable` si son conocidos e incompatibles |

`ReasonCodes[]`: `UNIT_NOT_CONVERTIBLE`, `MISSING_ECONOMIC_ATTRIBUTE`, `PENDING_UNIT`, `PRICE_UNCONFIRMED`, `TAX_UNKNOWN`, `FREIGHT_UNKNOWN`, `MAPPING_VARIANT`, `PRESENTATION_CHANGED`, `PRICE_STALE`.

### 9.2 Vista por producto
Proveedor · código y descripción original · precio recibido · unidad de compra · presentación · cantidad neta · precio normalizado + unidad · fecha de captura · IVA (incluido/excluido/desconocido) · flete · comparabilidad técnica · comparabilidad comercial · razones.

Sección separada: "Alternativas" con productos de `ProductRelationship` (sustitutos/compatibles), sin ranking de precio contra el producto principal.

### 9.3 Reglas
- **Menor precio unitario reportado:** se marca entre filas con `TechnicalComparability = Comparable`, aunque `CommercialComparability = Unknown`. Etiqueta exacta: *"Menor precio unitario reportado"*.
- **Menor costo comercial:** solo entre filas con `CommercialComparability = Comparable`. En el piloto normalmente no habrá ninguna; la columna se muestra vacía con la nota correspondiente.
- Nunca usar los términos "más barato", "costo total" o "puesto en obra" en el piloto.
- Si alguna fila tiene IVA/flete desconocido, mostrar banner fijo: *"Comparación de precio unitario reportado por el proveedor, antes de IVA y flete. No representa costo total puesto en obra."*
- Filas con `MAPPING_VARIANT` participan en el menor precio reportado pero llevan advertencia visible.
- Precios con `ConfirmationStatus = Pending` no existen como `ProductPrice` (§6.4), así que nunca aparecen.

### 9.4 Fórmulas (normativas)

Unidad destino: `NormalizedUnitId = Product.BaseUnitId`. Aritmética en `decimal` (no `double`), precisión interna de 6 decimales, redondeo `MidpointRounding.AwayFromZero` a 4 decimales al persistir; la UI muestra COP sin decimales.

**1. Cantidad neta por unidad de compra (`NetQuantity`)**

| Caso | Cálculo |
|---|---|
| Unidad del proveedor = unidad base | `1` |
| Misma dimensión, distinta unidad | `Factor` de `UnitConversion` (precedencia §5.5) |
| Unidad de dimensión `Package`/`Count` y base `Mass`/`Length`/`Volume` | Valor del atributo con `IsEconomicInput = 1` y `EconomicDimension` igual a la dimensión de la unidad base (peso de empaque, longitud, contenido) convertido a la unidad base |
| Unidad `Package` con contenido en unidades (caja x 100) y base `Count` | Atributo de cantidad por empaque |
| Ninguno aplica | `NULL` → `NormalizationStatus = MissingEconomicAttribute` o `NotConvertible` |

**2. Precio unitario reportado normalizado** (lo que usa el piloto)

```
NormalizedUnitPrice = RawUnitPrice / NetQuantity
```
Se toma `RawUnitPrice` tal como lo reporta el proveedor, sin ajustar IVA (desconocido en el piloto).

Ejemplos:
- Cemento, bulto 50 kg a 35.000 → base KG → `35.000 / 50 = 700 COP/kg`
- Tubo PVC de 6 m a 48.000 → base M → `48.000 / 6 = 8.000 COP/m`
- Caja de 100 tornillos a 12.500 → base UND → `12.500 / 100 = 125 COP/und`
- Varilla 1/2" barra 6 m a 22.000 con base KG → requiere peso por barra; si no hay atributo económico → `MissingEconomicAttribute`. Con base M → `22.000 / 6 = 3.666,6667 COP/m`

**3. Costo comercial normalizado** (solo si IVA y flete son conocidos)

```
PrecioSinIVA    = TaxIncluded ? RawUnitPrice / (1 + TaxRate) : RawUnitPrice
FletePorUnidad  = según FreightBasis:
                    PerPurchaseUnit → FreightAmount
                    PerOrder        → FreightAmount / FreightReferenceQuantity
                    PerBaseUnit     → FreightAmount × NetQuantity
CostoSinIVA     = (PrecioSinIVA + FletePorUnidad) / NetQuantity
CostoConIVA     = (PrecioSinIVA × (1 + TaxRate) + FletePorUnidad) / NetQuantity
```
- `TaxRate` como fracción (0,19), no porcentaje, validada en `[0, 1)`.
- `TaxIncluded = true` exige `TaxRate` para obtener `PrecioSinIVA`; `TaxIncluded = false` exige `TaxRate` para `CostoConIVA`. Sin `TaxRate` → no se calcula ningún costo comercial.
- `FreightAmount` está en la moneda del precio y su base la fija `FreightBasis`. `PerOrder` exige `FreightReferenceQuantity > 0`.
- El flete se trata sin IVA en el piloto (supuesto explícito).
- **Sin cálculos parciales:** si falta cualquier dato de la fórmula, `CostoSinIVA` y `CostoConIVA` quedan `NULL` y `CommercialComparability = Unknown`.
- Estas fórmulas de IVA y flete son reglas de negocio **del piloto**. Deben ser validadas por el responsable financiero antes de usarse en compras reales.
- El comparador comercial ordena por `CostoSinIVA` (IVA descontable) y muestra `CostoConIVA` como columna informativa.
- Si falta cualquier dato → `CommercialComparability = Unknown`; nunca se imputa un valor por defecto.

Pruebas unitarias obligatorias: los cuatro ejemplos anteriores más un caso con IVA incluido (19 %) y flete `PerOrder`.
- Filtros por fecha de captura (por defecto: último snapshot por proveedor).
- `PRICE_STALE` si el snapshot es más antiguo que N días (configurable, por defecto 30).

---

## 10. API REST

Adaptar rutas y convenciones del proyecto. DTOs explícitos; nunca entidades EF. Errores en el formato estándar de la solución (si no existe, `ProblemDetails`). Listados con paginación, filtros y ordenamiento.

### 10.1 Roles
Mapear al esquema de autorización existente:

| Rol | Permisos |
|---|---|
| `MPSI.Viewer` | Lectura de todo el módulo |
| `MPSI.Importer` | Viewer + cargar y procesar importaciones |
| `MPSI.Approver` | Viewer + aprobar/rechazar mappings, crear productos desde candidatos |
| `MPSI.CatalogAdmin` | Approver + editar/deprecar productos, atributos, unidades, conversiones |

### 10.2 Endpoints

| Método | Ruta | Rol | Notas |
|---|---|---|---|
| GET | `/api/mpsi/dashboard` | Viewer | |
| GET | `/api/mpsi/suppliers` | Viewer | |
| POST | `/api/mpsi/suppliers` | CatalogAdmin | |
| POST | `/api/mpsi/imports/preview` | Importer | Devuelve hojas visibles, fila de encabezado sugerida, 20 filas y mapeo sugerido |
| POST | `/api/mpsi/imports` | Importer | `force` opcional; 409 si hash repetido |
| GET | `/api/mpsi/imports` | Viewer | |
| GET | `/api/mpsi/imports/{id}` | Viewer | |
| GET | `/api/mpsi/imports/{id}/rows` | Viewer | Filtro por `ValidationStatus` |
| POST | `/api/mpsi/imports/{id}/process` | Importer | |
| GET | `/api/mpsi/products` | Viewer | |
| GET | `/api/mpsi/products/{id}` | Viewer | Incluye atributos y referencias vinculadas |
| POST | `/api/mpsi/products` | CatalogAdmin | |
| PUT | `/api/mpsi/products/{id}` | CatalogAdmin | Requiere `RowVersion` |
| POST | `/api/mpsi/matching/runs` | Approver | Lanza `MatchRun` con alcance |
| GET | `/api/mpsi/matching/runs/{runId}` | Viewer | |
| GET | `/api/mpsi/matching/pending` | Viewer | Bandeja: un ítem por `SupplierProductId` o por clúster |
| GET | `/api/mpsi/matching/{supplierProductId}` | Viewer | **`{id}` = SupplierProductId**; devuelve referencia, atributos y hasta 3 candidatos |
| POST | `/api/mpsi/matching/{supplierProductId}/approve` | Approver | **Solo candidatos modo B** (`CandidateProductId`). Un candidato modo A → `422 MODE_A_REQUIRES_CLUSTER`. Body en §10.3 |
| POST | `/api/mpsi/matching/{supplierProductId}/reject` | Approver | Body: `matchCandidateId`, `reason` |
| POST | `/api/mpsi/matching/{supplierProductId}/create-product` | Approver | Producto nuevo para **una sola** referencia. Si la referencia está en un clúster abierto, su membresía pasa a `Removed` (si era `Single`, el clúster pasa a `Expired`). No acepta otras referencias. Pasa por `MappingRules.ValidateMappingApproval`. Body en §10.3 |
| GET | `/api/mpsi/matching/clusters?status=` | Viewer | Bandeja de clústeres (modo A) |
| GET | `/api/mpsi/matching/clusters/{clusterId}` | Viewer | Miembros + matriz de compatibilidad entre pares |
| POST | `/api/mpsi/matching/clusters/{clusterId}/approve` | Approver | Única vía para aprobar pares modo A. Body en §10.3. `422` si hay pares `Unknown` o unidad base inválida; `409` por concurrencia |
| POST | `/api/mpsi/matching/clusters/{clusterId}/reject` | Approver | Body: `reason` |
| PUT | `/api/mpsi/supplier-products/{id}/attributes/{attributeId}` | Approver | Completa un atributo desconocido (`Source = Human`); recalcula compatibilidad |
| DELETE | `/api/mpsi/supplier-products/{id}/attributes/{attributeId}/human` | Approver | Revierte el valor humano (§5.11). Body: `reason` |
| POST | `/api/mpsi/units/aliases` | CatalogAdmin | Resuelve unidad pendiente y dispara reproceso |
| GET | `/api/mpsi/units` | Viewer | Incluye alias |
| POST / PUT | `/api/mpsi/units`, `/api/mpsi/units/{id}` | CatalogAdmin | Crear/editar; `IsActive = false` para inactivar |
| GET | `/api/mpsi/units/conversions?fromUnitId=&toUnitId=&categoryId=&productId=` | Viewer | |
| POST | `/api/mpsi/units/conversions` | CatalogAdmin | Valida unicidad por alcance e inversa (§5.5) |
| PUT | `/api/mpsi/units/conversions/{id}` | CatalogAdmin | Solo `Factor` e `IsActive`; cambio de factor dispara recálculo de precios normalizados |
| GET | `/api/mpsi/categories` | Viewer | Árbol con dimensiones permitidas y `UnitIsIdentity` |
| POST / PUT | `/api/mpsi/categories`, `/api/mpsi/categories/{id}` | CatalogAdmin | Incluye `UnitIsIdentity` (§5.5c) |
| PUT | `/api/mpsi/categories/{id}/dimensions` | CatalogAdmin | Reemplaza `CategoryAllowedDimension` |
| GET | `/api/mpsi/categories/{id}/attributes` | Viewer | Definiciones de atributos |
| POST / PUT | `/api/mpsi/categories/{id}/attributes`, `/api/mpsi/attributes/{id}` | CatalogAdmin | Todas las propiedades de §5.6; cambios de regla según §5.5c |
| GET | `/api/mpsi/supplier-products/unclassified` | Viewer | Bandeja "Sin clasificar" |
| PUT | `/api/mpsi/supplier-products/{id}/category` | Approver | Asigna categoría (`Human`); invalida mapping si existía |
| POST | `/api/mpsi/jobs/{id}/retry` | CatalogAdmin | Reintento manual de `FailedFatal` |
| GET | `/api/mpsi/products/{id}/relationships` | Viewer | Sustitutos y compatibles |
| POST | `/api/mpsi/products/{id}/relationships` | Approver | Body: `relatedProductId`, `relationType`, `reason` |
| DELETE | `/api/mpsi/products/{id}/relationships/{relId}` | Approver | Inactiva (no borra) |
| POST | `/api/mpsi/imports/{id}/rows/{rowId}/confirm-price` | Importer | Idempotente. Body: `action` (`Confirm`/`Correct`), `price` (si `Correct`), `reason`. Devuelve el snapshot |
| GET | `/api/mpsi/matching/export?runId=` | Viewer | CSV/JSON para evaluación (§12) |
| GET | `/api/mpsi/prices/compare?productId=&from=&to=` | Viewer | |
| GET | `/api/mpsi/prices/history?productId=&supplierId=` | Viewer | |

**Estado al crear producto desde homologación:** en el piloto, el Approver crea el producto directamente en `Active` (la aprobación del mapping es la revisión). Queda auditado. Productos creados manualmente vía `POST /products` nacen en `Draft`.

### 10.3 Contratos de aprobación y creación

```jsonc
// POST /matching/{supplierProductId}/approve   (solo modo B)
{ "matchCandidateId": 123, "mappingType": "Exact", "reason": "…", "rowVersion": "AAAAAAAAB9E=" }

// POST /matching/{supplierProductId}/create-product
{
  "categoryId": 12,
  "name": "Cemento gris uso general",
  "description": null,
  "baseUnitId": 5,                       // obligatorio
  "attributes": [ { "attributeId": 1, "value": "gris" } ],   // solo Role = Identity
  "mappingType": "Exact",                // debe coincidir con el tipo que calcula ValidateMappingApproval; si no, 422 MAPPING_TYPE_MISMATCH
  "presentation": { "PESO_EMPAQUE_KG": 50 },
  "reason": "…"
}

// POST /matching/clusters/{clusterId}/approve
{
  "productName": "Tubo PVC presión 1/2" RDE 21",
  "categoryId": 31,
  "baseUnitId": 8,                       // obligatorio
  "attributes": [ { "attributeId": 20, "value": "presion" } ],
  "members": [
    { "supplierProductId": 101, "mappingType": "Exact" },
    { "supplierProductId": 205, "mappingType": "Variant" }
  ],
  "removedSupplierProductIds": [ 330 ],
  "reason": "…",
  "rowVersion": "AAAAAAAAB9E="
}
```

Validación de `baseUnitId` (creación individual y de clúster):
- Unidad activa.
- Dimensión de la unidad incluida en `CategoryAllowedDimension` de la categoría (§5.5b).
- Para cada referencia vinculada, debe poder calcularse `NetQuantity` hacia `baseUnitId` (§9.4) o la respuesta incluye advertencia `PRICE_NOT_NORMALIZABLE` por referencia (no bloquea la aprobación, sí la comparación).
- Se audita junto con el producto.
- `attributes` debe incluir todos los atributos con `IsRequiredForApproval = 1` de la categoría; si no, `422`.

Secuencia obligatoria de `create-product` (una sola transacción):
1. Validar categoría activa, `baseUnitId` (arriba) y atributos requeridos con su `DataType`.
2. Construir en memoria el producto con sus atributos.
3. Ejecutar `MappingRules.ValidateMappingApproval` entre la referencia y ese producto con el `mappingType` solicitado. Rechazo → `422` con el código del validador; no se crea nada.
4. Insertar `Product` (código por `SEQUENCE`), `ProductAttributeValue`, `ProductMapping` aprobado; cerrar membresía de clúster; auditar todo con el mismo `CorrelationId`.

---

## 11. Frontend React

Área MPSI dentro de la navegación existente. Reutilizar sistema de diseño, tablas, formularios, estado y manejo de errores existentes. Ocultar acciones según rol.

1. **Dashboard:** importaciones recientes, referencias totales, pendientes por banda, errores.
2. **Proveedores:** listado y detalle.
3. **Importaciones:** cargar → elegir hoja → confirmar encabezado → mapear columnas → previsualizar → procesar → reporte.
4. **Homologación:** referencia recibida con texto original; tabla lado a lado de atributos separando **identidad** (coincide / falta / contradice) y **presentación** (solo informativa); hasta 3 candidatos; explicación; acciones aprobar (`Exact`/`Variant`), rechazar (motivo obligatorio), crear producto, registrar como sustituto/compatible. Vista de clúster para modo A con matriz de compatibilidad entre todos los miembros y opción de quitar miembros. Atajos de teclado para revisión rápida.
5. **Catálogo maestro:** búsqueda, ficha, categoría, unidad, atributos, referencias vinculadas.
6. **Comparador:** tabla por producto con comparabilidad técnica y comercial, razones, marca de "Menor precio unitario reportado", banner de IVA/flete y sección separada de alternativas.
7. **Historial:** variación temporal por producto y proveedor.

---

## 12. Evaluación con GroundTruth

### 12.1 Principios
- El script de evaluación vive **fuera** del módulo (p. ej. `tools/mpsi-eval/`, Python o C# consola).
- Consume `GET /api/mpsi/matching/export` y el archivo de control. Nunca escribe en la base de datos.
- La primera medición (línea base) se hace **sin** haber mirado GroundTruth para ajustar reglas.

### 12.2 Proceso
1. Base de datos limpia + seeds.
2. Importar solo los tres archivos comerciales.
3. Ejecutar `MatchRun` completa sin intervención humana.
4. Exportar candidatos con `MatchRunId`.
5. Ejecutar el script y guardar el reporte con `MatchRunId`, `ConfigVersion`, `NormalizationVersion`.

### 12.3 Métricas
Prerrequisito: GroundTruth 1.2 cubre las 756 referencias (§3.2).

Dos evaluaciones separadas:
1. **Identidad (matching):** un par `(refA, refB)` de proveedores distintos es positivo si comparten `TruthProductId`. Incluye variantes, porque se vinculan al mismo producto. Usan esta definición: Recall@3, Precision@1, falsos positivos/negativos, Exact falsos, conflictos omitidos y métricas de clúster.
2. **Tipo de relación:** sobre pares positivos **encontrados**, compara `SuggestedRelation` con lo esperado (`Exact` si ambas referencias tienen `RelationType = Exact`; `Variant` si alguna es `Variant`). Métrica: exactitud de tipo y matriz de confusión Exact/Variant por familia.

**A nivel de par:**

| Métrica | Definición |
|---|---|
| Recall@3 | % de pares positivos donde la contraparte aparece en el top-3 de la referencia |
| Precision@1 | % de candidatos Rank 1 que son pares positivos |
| Falsos positivos | Candidatos en banda High que no son pares positivos |
| Falsos negativos | Pares positivos sin aparecer en top-3 |
| Exact falsos | Candidatos con `SuggestedRelation = Exact` sobre pares no positivos, **o** sobre pares positivos cuyo tipo esperado es `Variant` |
| Conflictos omitidos | Universo: pares **almacenados** en `MatchCandidate` de la corrida con `TruthProductId` distinto. Conflicto omitido = par de ese universo con `CriticalCompatibility = Compatible`. Los pares no generados (excluidos por bloqueo de categoría o fuera del top-N) no cuentan aquí; se reportan aparte como `pares negativos no evaluados` |
| Fallos de categorización | Pares positivos cuyas referencias quedaron en categorías hoja distintas y por eso nunca se compararon. **No** se cuentan como falsos negativos del matching; se reportan como error de clasificación/normalización |
| Negativos en banda alta | Pares almacenados con `TruthProductId` distinto en banda High |

**A nivel de clúster (modo A):**

| Métrica | Definición |
|---|---|
| Pureza de clúster | % de clústeres cuyos miembros comparten todos el mismo `TruthProductId` |
| Completitud de clúster | % de grupos verdaderos (con ≥ 2 proveedores) recuperados íntegros en un clúster |
| Fusiones falsas | Clústeres con miembros de 2 o más `TruthProductId` |

**Trampas:** resultado individual de cada referencia `IsTrap = true` (qué candidato recibió, banda, `CriticalCompatibility`), reportado aparte.

**Operativas:** % enviado a revisión; tasa de importación correcta (filas `Valid` / filas con datos válidos esperados); filas con `AMBIGUOUS_DECIMAL`.

Todo desglosado por familia.

### 12.4 Metas iniciales del piloto
| Métrica | Meta |
|---|---|
| Exact falsos | **0** |
| Fusiones falsas de clúster | **0** |
| Trampas con `Exact` incorrecto | **0** |
| Pureza de clúster | ≥ 95 % |
| Recall@3 global | ≥ 90 % |
| Precision@1 global | ≥ 80 % |
| Recall@3 por familia | ≥ 80 % |
| Tasa de importación correcta | 100 % |

Si no se cumplen en la línea base, se documenta y se calibra; luego se repite la medición. Si se crea un conjunto de validación separado, la medición final se hace sobre ese conjunto.

---

## 13. Criterios de aceptación

- [ ] Los tres Excel se importan y se conserva cada fila original (`ImportRow` inmutable).
- [ ] Cada precio se rastrea a proveedor, archivo, lote y fila.
- [ ] Se detectan duplicados de archivo (hash) y de código, y errores de formato.
- [ ] El parseo de precios es-CO pasa todos los casos de §6.4.
- [ ] El sistema genera candidatos sin leer GroundTruth; hojas ocultas son ignoradas.
- [ ] Ninguna referencia con `Conflict` o `Unknown` crítico se sugiere ni se aprueba como `Exact`.
- [ ] Sustitutos y compatibles nunca comparten `ProductId`; viven en `ProductRelationship`.
- [ ] Ningún clúster se forma por transitividad; todo par de miembros es compatible.
- [ ] Diferencias de presentación (50 kg vs 25 kg, 6 m vs 12 m) no generan `Conflict`.
- [ ] Un cambio de unidad o presentación sin cambio de descripción se detecta en la reimportación.
- [ ] El comparador marca "Menor precio unitario reportado" con los datos del piloto (sin IVA ni flete).
- [ ] Ninguna aprobación (individual o de clúster) vincula referencias con atributos críticos `Unknown` o `Conflict`.
- [ ] Una referencia no puede estar en dos clústeres abiertos (garantizado por índice).
- [ ] Precios ambiguos no generan snapshot hasta confirmarse; el valor original se conserva.
- [ ] Unidades no reconocidas se guardan como `NULL` + estado, y se normalizan al resolverse sin alterar las columnas crudas.
- [ ] Los precios normalizados coinciden con las fórmulas de §9.4 en las pruebas.
- [ ] `validate_groundtruth` pasa antes de la línea base.
- [ ] Solo `MPSI.Approver` o superior aprueba/rechaza; la API lo valida.
- [ ] No existen dos mappings `Approved` para la misma referencia (garantizado por índice).
- [ ] Una referencia aprobada conserva su mapping en reimportaciones cuando `ApprovalIdentityFingerprint` no cambia, según §5.9. Un `DescriptionHash` idéntico no garantiza por sí solo que el mapping se conserve.
- [ ] Ninguna de las tres rutas de aprobación permite un `MappingType` distinto al que calcula `MappingRules.ValidateMappingApproval`.
- [ ] Un cambio de identidad crítico devuelve la referencia a revisión.
- [ ] Un rechazo no reaparece salvo reconsideración.
- [ ] El comparador marca "Menor precio unitario reportado" solo entre filas con `TechnicalComparability = Comparable`, y "Menor costo comercial" solo entre filas con `CommercialComparability = Comparable`.
- [ ] Los precios anteriores permanecen disponibles tras una nueva importación.
- [ ] Las decisiones quedan auditadas con usuario y `CorrelationId`.
- [ ] La línea base reporta las métricas de §12.3 por familia.
- [ ] Las pruebas de §14 pasan en CI o localmente con evidencia.

---

## 14. Pruebas automatizadas mínimas

### Unitarias
- Parseo de precios es-CO (todos los casos de §6.4).
- Detección de encabezado y sugerencia de mapeo.
- Normalización: tildes, abreviaturas, fracciones (`1/2"`, `1 1/2"`, `1-1/2"`), unidades y alias.
- Extracción de atributos por familia:
  - cemento gris vs blanco; 42.5 kg vs 50 kg;
  - acero: diámetros (3/8", 1/2", No. 4), longitudes (6 m, 12 m), grados (60, 420);
  - PVC presión vs sanitario vs conduit; RDE 21 vs 26;
  - tornillos de distintas medidas y materiales.
- Conversión de unidades: convertible, no convertible, conversión por producto, precedencia.
- Reglas críticas: contradicción bloquea `Exact`; desconocido bloquea `Exact`.
- Cálculo de score, veto por `Conflict`, tope por `Unknown`, denominador cero.
- Separación identidad/presentación: cemento gris UG 50 kg vs 25 kg → `Compatible`; PVC presión 1/2" tubo 3 m vs 6 m → `Compatible`.
- Fingerprints: misma descripción con unidad distinta → solo cambia `PresentationFingerprint` (salvo categoría con `UnitIsIdentity`); misma descripción con longitud distinta → solo cambia `PresentationFingerprint`; atributo crítico distinto → cambia `IdentityFingerprint`.
- Formación de clústeres: A≈B, B≈C, A⊥C → A y C nunca en el mismo clúster.
- Pares canónicos de modo A; sin autoreferencia; sin pares del mismo proveedor.
- Caracteres no latinos y valores no interpretables (casos de §3.3).

### Integración (SQL Server de prueba / Testcontainers si el proyecto lo usa)
- Lectura de cada Excel simulado.
- Filas vacías, precios inválidos, códigos repetidos.
- Idempotencia: misma importación dos veces → 409; con `force` → `Duplicate` sin precios.
- Reimportación con descripción igual / cambio no crítico / cambio crítico.
- Aprobación transaccional y unicidad de mapping aprobado.
- Concurrencia: dos aprobaciones simultáneas → una 409.
- Rechazo y supresión en corrida siguiente.
- Preservación del historial de precios.
- Prevención de candidatos duplicados por corrida (ambos índices filtrados).
- Aprobación transaccional de clúster: fallo en un mapping revierte todo.
- Un miembro no puede estar en dos clústeres `Pending`.
- `ProductRelationship` no altera el comparador.
- Rechazo en modo A suprime el par en ambos sentidos.
- Reimportación con cambio de presentación: mapping conservado, advertencia `PRESENTATION_CHANGED`.
- Reimportación con cambio solo de unidad (bulto → kg) en categoría sin `UnitIsIdentity`: no reabre revisión.
- Aprobación de clúster con par `Unknown` → 422; tras completar el atributo → aprobación exitosa.
- Aprobación individual de un miembro mientras su clúster está abierto → aprobación del clúster responde 409.
- Dos `MatchRun` simultáneas → la segunda falla.
- Confirmación y corrección de precio ambiguo: `OriginalParsedPrice` intacto, snapshot creado una sola vez.
- Resolución de unidad pendiente: recálculo de columnas derivadas, columnas crudas intactas, auditoría.
- Ranking modo A: par en top-3 de un solo lado se conserva con ambos rankings; la API lo muestra invertido desde el otro lado.
- Determinismo: dos corridas sobre los mismos datos con filas en distinto orden producen los mismos clústeres y rankings.
- Empates de score se resuelven por el orden de §4.3.1.
- Clúster A-B-C con A-C fuera del top-N: el motor evalúa A-C (`ClusterCheck`) antes de formar el clúster.
- `approve` individual con candidato modo A → 422.
- Clúster y `create-product` sin `baseUnitId` o con unidad de dimensión inválida → 422.
- `TextScore` y `AttributeScore` reproducen valores esperados en casos fijos (incluido atributo presente en un solo lado).
- Exact vs Variant vs None con `AllowsVariant`.
- Conversión directa e inversa; conversión duplicada o inversa activa en el mismo alcance → rechazo.
- Confirmación de precio repetida → mismo snapshot; índice único `ImportRowId`.
- Validaciones de IVA/flete: `TaxIncluded` sin `TaxRate`, `PerOrder` sin cantidad, `TaxRate = 1`.
- Reversión de atributo humano que sostiene un mapping → mapping `Superseded`.
- Importador: ZIP bomb, demasiadas hojas, fórmula sin caché, archivo corrupto, timeout.
- Recuperación: job `Running` con lease vencido al reiniciar → reprocesa sin duplicar.
- Mismo archivo para dos proveedores → permitido con advertencia.
- Validador: PVC presión unión soldada vs roscada (`AllowsVariant = 1`) → `Exact` solicitado = `MAPPING_TYPE_MISMATCH`, `Variant` = OK.
- Validador: diferencia en no crítico con `AllowsVariant = 0` → `NONCRITICAL_BLOCKING_DIFF` en las tres rutas.
- Fingerprints: cambio en no crítico `AllowsVariant = 0` → cambia `ApprovalIdentityFingerprint` → mapping `Superseded`; cambio en no crítico `AllowsVariant = 1` → solo `VariantFingerprint` → revisión ligera, mapping conservado.
- Clúster `Single`: `MinPairScore` nulo, matriz vacía, aprobación con un miembro; `create-product` sobre la misma referencia → clúster `Expired`.
- Consenso: casos `Agreed`, `PartiallyUnknown`, `Varies`, `Unknown`; `PartiallyUnknown` no aceptado si no viene explícito en el DTO.
- Ranking: un par `ClusterCheck` no cambia el top-3 de bandeja de ninguna de sus referencias.
- Inserción canónica: el mismo par generado desde ambos lados produce una sola fila con rankings correctos.
- Rechazo consultado desde cualquiera de las dos referencias suprime el par.
- Corrección de precio: `ProductPrice.RawUnitPrice` = valor corregido; `OriginalParsedPrice` y `ImportRow.RawPrice` intactos.
- Cambio solo textual de la descripción: cambia `IdentityFingerprint`; no cambian `ApprovalIdentityFingerprint` ni `VariantFingerprint`; el mapping se conserva y un rechazo previo sigue suprimido.
- Rechazo modo B se reconsidera cuando el CatalogAdmin cambia un atributo crítico del producto destino.
- Formación de clúster: dos referencias con no crítico `AllowsVariant = 0` distinto → `PairCompatibility = Conflict`, nunca en el mismo clúster; con `AllowsVariant = 1` → `Variant`, sí pueden.
- `ValidatePairCompatibility` y `ValidateMappingApproval` producen resultados coherentes (tabla de mapeo de §5.14).
- Atributo `Presentation` con `IsEconomicInput = 1` normaliza precio y no afecta identidad.
- Jobs: reintento con `NextAttemptAt` futuro no se toma antes de tiempo; tras reinicio, job `Running` con lease vencido se retoma; tras `MaxAttempts`, `FailedFatal`; reintento manual.
- Administración de conversiones: duplicado en el mismo alcance → 409; inversa activa → 409; cambio de factor recalcula precios normalizados sin tocar columnas crudas.
- `CategoryAllowedDimension`: `baseUnitId` de dimensión no permitida → 422; herencia desde la categoría padre.
- Cambio de regla (`AllowsVariant`) → `RULES_CHANGED`, mapping no invalidado automáticamente.
- Identificadores fuertes: GTIN con dígito de control inválido ignorado; GTIN igual + conflicto crítico → `Conflict` con `ID_ATTRIBUTE_CONTRADICTION`; MPN con marca distinta no cuenta.
- Categoría: referencia sin regla aplicable → "Sin clasificar", fuera del matching; asignación humana la incorpora a la siguiente corrida.
- Autorización: Viewer no puede aprobar.
- Hoja oculta no listada en preview.

---

## 15. Configuración

Sección `Mpsi` en la configuración existente (sin secretos):

```json
"Mpsi": {
  "Import":   { "MaxFileSizeMb": 10, "MaxUncompressedMb": 100, "MaxCompressionRatio": 100,
                "MaxRows": 20000, "MaxSheets": 20, "MaxColumns": 200, "HeaderScanRows": 20,
                "ReadTimeoutSeconds": 60, "BatchTimeoutMinutes": 10 },
  "Jobs":     { "MaxAttempts": 3, "LeaseMinutes": 10 },
  "Matching": { "WeightText": 0.4, "WeightAttr": 0.6, "HighThreshold": 95,
                "ReviewThreshold": 75, "MaxCandidates": 3, "MaxStoredPerSide": 10,
                "TextWeights": { "TokenSetRatio": 0.6, "TokenSortRatio": 0.4 },
                "SemanticEnabled": false },
  "Prices":   { "StaleDays": 30 },
  "Normalization": { "DictionaryFile": "mpsi-normalization.v1.json" }
}
```

Todo cambio de pesos o umbrales incrementa `ConfigVersion`.

---

## 16. Orden de trabajo para Cursor

### Fase 0 — Inspección (sin modificar código)
Entregar un informe con esta plantilla:

1. Estructura de la solución (árbol de proyectos y capas).
2. Proyectos, dependencias y versiones clave.
3. DbContext(s), estrategia de migraciones, esquemas SQL existentes.
4. Autenticación y autorización (esquema, roles/policies, cómo se protegen endpoints).
5. Manejo de errores y formato de respuesta (middleware, ProblemDetails u otro).
6. Logging y correlación.
7. Auditoría existente (si hay).
8. Background jobs existentes (si hay).
9. Librería Excel existente (si hay).
10. Frontend: router, navegación, sistema de diseño, tablas, formularios, estado, cliente HTTP.
11. Convenciones de pruebas (frameworks, base de datos de prueba).
12. Convenciones de despliegue.
13. **Riesgos y preguntas abiertas.**
14. **Lo que NO se va a tocar.**
15. Plan por fases adaptado a lo encontrado.

### Fase 1 — Diseño y persistencia
Entidades, relaciones, `SEQUENCE`, índices (incluidos filtrados), `CHECK`, `rowversion`. Seeds: categorías, unidades, alias, conversiones base, definiciones de atributos, tres proveedores. Sin precios. Migración aplicada solo en local.

### Fase 2 — Importador
Preview, hojas visibles, encabezado, mapeo, validaciones, parseo es-CO, staging, `ImportRow` + `ImportRowResult`, `SupplierProduct` con versionado, snapshot de precios, reporte.

### Fase 3 — Homologación
Diccionario versionado, normalización, extracción a `SupplierProductAttribute` con `Role`, fingerprints, `MatchRun`, pares modo A y B, score, explicación, formación de clústeres sin transitividad, supresión de rechazos, bandeja de referencias y de clústeres, aprobación transaccional, `ProductRelationship`, auditoría.

**Primero el motor determinista.** Ninguna IA generativa hasta tener línea base medida (§8.6).

### Fase 4 — Comparador
Conversión de unidades, estado de comparabilidad, razones, filtros por fecha, historial.

### Fase 5 — Evaluación
Requiere el paquete de datos 1.2 (§3.2). Script separado, línea base, reporte por familia y de trampas, documentación de errores, calibración, nueva medición.

Las fases 0 a 4 pueden avanzar mientras se completa el paquete de datos 1.2.

### Al terminar cada fase, entregar
- Archivos creados/modificados.
- Migraciones y su SQL generado (`dotnet ef migrations script`).
- Comandos para ejecutar y probar.
- Pruebas ejecutadas con resultado.
- Pendientes y riesgos.

**No declarar una fase completa si sus pruebas no se ejecutaron.**

---

## 17. Instrucción final de ejecución

Comienza **únicamente** por la Fase 0. Devuelve el informe con la plantilla de §16 y un plan adaptado a la estructura real. No inventes nombres de proyectos, tablas, namespaces ni patrones. Tras la aprobación del plan, implementa por fases, dentro del alcance del piloto y sin afectar módulos existentes.

---

## 18. Cambios respecto a la versión 1.0

| # | Cambio | Motivo |
|---|---|---|
| 1 | Estrategia de arranque en frío (modos A y B, clústeres) | El catálogo inicia vacío |
| 2 | `SupplierProductAttribute` | Faltaba dónde guardar atributos extraídos |
| 3 | `MatchRun` | Idempotencia y reproducibilidad de la evaluación |
| 4 | `MatchRejection` | Regla concreta para rechazos que reaparecen |
| 5 | `UnitAlias`, `UnitConversion`, `NormalizedUnitId` | Conversión explícita y precio normalizado con unidad |
| 6 | `ImportRow` inmutable + `ImportRowResult` | Contradicción en 1.0 |
| 7 | Regla de versionado con `DescriptionHash` y `SupplierProductHistory` | 1.0 lo dejaba sin definir |
| 8 | Sin `CurrentProductId` | Evitar denormalización en el piloto |
| 9 | Índice filtrado obligatorio para mapping aprobado | Soportado por SQL Server |
| 10 | `SEQUENCE` para `OfficialCode`; `rowversion` | Concurrencia |
| 11 | Fórmula de score, bandas y veto explícitos | Umbrales sin escala en 1.0 |
| 12 | Contrato de `ExplanationJson` | Explicabilidad verificable |
| 13 | Estados de comparabilidad + códigos de razón | Reglas del comparador implementables |
| 14 | Parseo es-CO, hojas ocultas ignoradas, detección de encabezado | Riesgos reales del importador |
| 15 | Hash duplicado → 409 / `force` → `Duplicate` sin precios | Comportamiento definido |
| 16 | Roles y matriz de permisos | Autorización explícita |
| 17 | `{id}` de matching = `SupplierProductId`; endpoints de runs, clústeres y exportación | Ambigüedad de API |
| 18 | Métricas por par, Recall@3, Precision@1 y metas numéricas | Criterios medibles |
| 19 | Embeddings/LLM fuera del piloto (flag apagado) | Evitar implementación especulativa |
| 20 | Plantilla de informe para Fase 0 | Diagnóstico comparable y completo |

---

## 19. Cambios respecto a la versión 1.1

| # | Cambio | Sección | Motivo |
|---|---|---|---|
| 1 | Estructura real y requerida de GroundTruth; cobertura de 756 referencias; columnas `IsTrap`/`TrapReason`; revisión individual de las 6 trampas | §3.1–3.2, §12 | GroundTruth tenía 750 etiquetas y otra estructura |
| 2 | `MatchCluster` y `MatchClusterMember`; algoritmo de clique sin transitividad; aprobación transaccional | §4.3.1, §5.16b | Los clústeres no tenían entidad ni reglas |
| 3 | `ProductMapping` solo `Exact`/`Variant`; nueva `ProductRelationship` para `Substitute`/`Compatible` | §5.14, §5.14b, §8.3 | Evitar contaminar el catálogo y el comparador |
| 4 | `Role` del atributo: `Identity`, `Presentation`, `Economic`; tabla de atributos rehecha | §5.6, §7.3, §8.2 | El peso del empaque no define identidad técnica |
| 5 | Comparabilidad técnica y comercial separadas; "Menor precio unitario reportado" | §9 | Sin IVA ni flete, la 1.1 no podía marcar ningún mínimo |
| 6 | Dos índices únicos filtrados en `MatchCandidate`; pares canónicos; sin autoreferencia ni mismo proveedor | §5.16 | Índice con columnas nulas no garantizaba unicidad |
| 7 | `MatchRejection` con `TargetProductId` y `TargetSupplierProductId` con FK | §5.17 | Eliminar relación polimórfica |
| 8 | `IdentityFingerprint` y `PresentationFingerprint` | §5.9 | La descripción sola no detecta cambio de unidad o longitud |
| 9 | `CriticalCompatibility` = `Compatible`/`Conflict`/`Unknown` | §5.16, §8.2 | Un booleano no distinguía conflicto de desconocido |
| 10 | Historial con unidad, atributos y fingerprints | §5.10 | Historial incompleto |
| 11 | Archivo de control separado físicamente | §3 | Tiene hojas visibles |
| 12 | Precio ambiguo requiere confirmación antes de entrar al comparador | §6.4 | Evitar errores de ×1000 |
| 13 | Comportamiento con denominador cero y tope por `Unknown` | §8.2 | No estaba definido |
| 14 | Anomalías de datos (`桶`, "calibre Spiral") documentadas y tratadas | §3.3, §7.1 | Datos de prueba con ruido no declarado |
| 15 | Métricas de clúster y de trampas; metas de 0 fusiones falsas | §12.3–12.4 | Medir el modo A |
| 16 | Endpoints de clústeres, relaciones y confirmación de precio | §10.2 | Nuevas entidades |
| 17 | Motor determinista primero; IA generativa solo tras línea base | §8.6, §16 | Base medible antes de agregar IA |

---

## 20. Cambios respecto a la versión 1.2

| # | Cambio | Sección | Motivo |
|---|---|---|---|
| 1 | Aprobación de clúster exige `Compatible` en todos los pares; `Unknown` → 422 hasta completar el atributo; validador único compartido | §4.3.1, §5.14, §5.16b | La aprobación de clúster podía eludir las reglas del mapping individual |
| 2 | Atributo completado por humano (`Source = Human`) y endpoint para hacerlo | §5.11, §10.2 | Mecanismo para resolver `Unknown` |
| 3 | `ImportRowResult` con campos de confirmación; precio pendiente no genera snapshot | §5.13, §6.4, §5.18 | `NeedsConfirmation` no existía en el modelo |
| 4 | Unidad pendiente como `NULL` + estado; `RawUnitText`; columnas de precio crudas inmutables y derivadas recalculables | §5.13, §5.18 | La FK de unidad no admitía unidades pendientes |
| 5 | `RankFromSource` y `RankFromCandidate` | §5.16 | Un solo `Rank` no representa ambos lados del par |
| 6 | Unidad comercial fuera de `IdentityFingerprint` salvo `UnitIsIdentity` por categoría | §5.6, §5.9, §14 | Coherencia con la separación identidad/presentación |
| 7 | Fórmulas normativas de cantidad neta, precio normalizado y costo comercial, con ejemplos y redondeo | §9.4 | Evitar implementaciones divergentes |
| 8 | `IsOpen` + índice filtrado en miembros; una sola `MatchRun` activa; reglas de 409 | §5.15, §5.16b | La unicidad dependía del servicio |
| 9 | Checklist y script de validación del paquete de datos 1.2 | §3.4 | Demostrar que GroundTruth está completo antes de medir |
| 10 | Estado "congelada para implementación" | Encabezado | Cambios futuros por nueva versión, no por interpretación |

---

## 21. Cambios respecto a la versión 1.3

| # | Prioridad | Cambio | Sección |
|---|---|---|---|
| 1 | P0 | `MatchingWeight` y `AllowsVariant` por atributo; tabla de pesos iniciales por familia | §5.6 |
| 2 | P0 | Fórmula exacta de `TextScore`; tratamiento de atributos presentes en un solo lado | §8.2 |
| 3 | P0 | `approve` individual solo para modo B; modo A solo por clúster; `create-product` limitado a una referencia | §10.2 |
| 4 | P0 | Snapshot único por `ImportRowId`; confirmación idempotente | §5.18, §10.2 |
| 5 | P0 | Orden determinista de pares y desempate de clústeres | §4.3.1 |
| 6 | P0 | Evaluación completa de pares del clúster (`ClusterCheck`); ausencia ≠ compatibilidad; matriz guardada | §4.3.1, §5.16, §5.16b |
| 7 | P0 | `baseUnitId` obligatorio y validado al crear producto (individual y clúster) | §10.3 |
| 8 | P1 | `IdentityFingerprint` con todos los atributos de identidad + `CriticalIdentityFingerprint` | §5.9 |
| 9 | P1 | Dirección matemática de conversiones y unicidad por alcance | §5.5 |
| 10 | P1 | `NeedsConfirmation` → `RequiredConfirmation` (histórico); `ConfirmationStatus` fuente de verdad | §5.13 |
| 11 | P1 | Validaciones de IVA y flete; sin costos parciales; advertencia de validación financiera | §5.18, §9.4 |
| 12 | P1 | Límites de seguridad del importador (descomprimido, hojas, columnas, fórmulas, timeouts) | §6.1 |
| 13 | P1 | `ProcessingJob` con lease, reintentos, recuperación al reiniciar e idempotencia | §6.6 |
| 14 | P1 | Contratos (DTO) de aprobación individual, creación y clúster | §10.3 |
| 15 | P2 | Reversión auditada de atributos humanos | §5.11 |
| 16 | P2 | Pares almacenados separados de candidatos de bandeja; presentación desde ambos extremos | §5.16 |
| 17 | P2 | Decisión concreta para las dos anomalías de datos | §3.3 |
| 18 | P2 | `FileHash` único por proveedor | §5.12 |
| 19 | P2 | Universo operativo de "conflictos omitidos" | §12.3 |
| 20 | — | Estado "candidata a congelación"; prohibición expresa a Cursor sobre GroundTruth | Encabezado |

Nota: `RawUnitText` ya figuraba como columna inmutable en la 1.3 (§5.18); no requirió cambio.

---

## 22. Cambios respecto a la versión 1.4

| # | Prioridad | Cambio | Sección |
|---|---|---|---|
| 1 | P0 | `MappingApprovalValidator` con algoritmo completo: críticos + no críticos con `AllowsVariant` + coherencia del `MappingType` solicitado | §5.14 |
| 2 | P0 | `CriticalIdentityFingerprint` → `ApprovalIdentityFingerprint` (críticos + no críticos con `AllowsVariant = 0`) y `VariantFingerprint`; orden de evaluación | §5.9 |
| 3 | P0 | GroundTruth: se elimina `GroupId`; `TruthProductId` = producto maestro (incluye variantes); `IsCanonical`; dos evaluaciones separadas (identidad y tipo) | §3.2, §3.4, §12.3 |
| 4 | P0 | Criterio de aceptación basado en `DescriptionHash` reemplazado | §13 |
| 5 | P0 | Clúster `Single` definido; algoritmo de consenso de atributos sin inferencia | §4.3.1, §5.16b |
| 6 | P1 | Ranking sobre el universo completo antes de límites; `ClusterCheck` no altera la bandeja | §5.16 |
| 7 | P1 | `create-product` con secuencia transaccional y validador obligatorio | §10.2, §10.3 |
| 8 | P1 | Cadena de valores de precio corregido hasta el snapshot | §6.4 |
| 9 | P1 | Asignación canónica de rankings; rechazos normalizados al par canónico | §5.16, §5.17 |
| 10 | P2 | `AlternativeClusterId` como columna del miembro, informativa | §5.16b |
| 11 | P2 | Fallos de categorización separados de falsos negativos | §12.3 |
| 12 | P2 | Pruebas de validador, fingerprints, clúster `Single`, consenso, ranking canónico y corrección de precio | §14 |
| 13 | — | Estado: **CONGELADA** | Encabezado |

---

## 23. Cambios respecto a la versión 1.4.1

| # | Prioridad | Cambio | Sección |
|---|---|---|---|
| 1 | P0 | `ApprovalIdentityFingerprint` y `VariantFingerprint` definidos explícitamente **sin descripción**; `MatchRejection` guarda fingerprints de aprobación de ambos lados (incluido producto destino en modo B) | §5.9, §5.17 |
| 2 | P1 | Formación de clústeres con `PairCompatibility` (incluye no críticos con `AllowsVariant = 0`) | §4.3.1, §5.16, §5.16b |
| 3 | P1 | `Role` ∈ {`Identity`, `Presentation`} + `IsEconomicInput` y `EconomicDimension` independientes | §5.6, §9.4 |
| 4 | P1 | `NextAttemptAt`, elegibilidad de jobs, backoff y reintento manual | §6.6 |
| 5 | P1 | `CategoryAllowedDimension`, reglas de cambio de catálogo y endpoints de administración | §5.5b, §5.5c, §10.2 |
| 6 | P1 | Identificadores fuertes normativos; nunca anulan conflictos técnicos | §8.1.1, §6.2 |
| 7 | P1 | Una sola regla de categoría: misma categoría hoja | §4.3.1, §8.1 |
| 8 | P2 | `MappingRules` con dos operaciones: `ValidatePairCompatibility` y `ValidateMappingApproval` | §5.14, §5.16b |
| 9 | — | **Hallazgo propio:** `SupplierProduct` no tenía categoría. Se agregan `CategoryId`, `CategorySource`, bandeja "Sin clasificar" y asignación humana | §5.9, §10.2 |
| 10 | — | Fila "Presentación esperada" devuelta a la tabla de GroundTruth; DTO de `create-product`; criterio del comparador con `TechnicalComparability`; pruebas nuevas | §3.2, §10.3, §13, §14 |