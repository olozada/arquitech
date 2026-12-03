# Unificación de unidades (Excel → sistema)

## Catálogo oficial

Ver `CatalogoUnidadesObra` en `backend/src/Arquitectos.Infrastructure/Presupuestos/` (26 unidades: m2, m3, ml, kg, und, glb, bulto, mez, etc.).

Los alias de Excel (UN, GLOBAL, Lb, 1:2:3…) se resuelven con `TextoPresupuesto.CanonicaUnidad`.

## Informes generados

| Archivo | Contenido |
|---------|-----------|
| `analisis_unidades_excel.json` | Hojas, variantes y catálogo unificado de los 4 libros |
| `conceptos_unidades_excel.json` | Mismo payload + lista de conceptos y **conflictos** (misma descripción, distinta unidad) |

Regenerar: `dotnet run --project backend/tools/AnalizarExcel/AnalizarExcel.csproj`

## Conflictos concepto → unidad (entre obras)

1. Divisiones de Baño Vidrio Templado → m2 / und  
2. Entramado Cubierta → kg / m2  
3. Revoque Impermeabilizado Fachada → m2 / ml  
4. Revoque Impermeabilizado Terraza → m2 / ml  

Corregir en catálogo de conceptos o separar descripciones antes de importar masivamente.

## Reglas en la app

- Presupuesto: selector obligatorio de unidad del catálogo; aprobación bloqueada si falta.
- Import: no crea unidades arbitrarias; solo las del catálogo (tras `SemillaUnidadesObra`).
- Concepto: columna `UnidadMedidaId` (migración `ConceptoUnidadMedidaCatalogo`).