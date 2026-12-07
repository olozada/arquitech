namespace Arquitectos.Application.Dashboard;

public sealed record KpiDto(
    string Codigo,
    string Titulo,
    decimal Valor,
    decimal? ValorAnterior,
    decimal? VariacionPct,
    string Formato,
    decimal? Complemento = null);

public sealed record PuntoMensualDto(int Anio, int Mes, decimal Valor, int Actas, decimal? ValorAnioAnterior);

public sealed record PuntoPrecioDto(int Anio, int Mes, decimal Promedio, decimal Minimo, decimal Maximo, int Lineas);

public sealed record RankingDto(
    int Id,
    string Nombre,
    decimal Valor,
    int Actas,
    decimal Participacion,
    decimal ParticipacionAcumulada);

public sealed record AlertaDto(
    string Tipo,
    string Severidad,
    string Titulo,
    string Detalle,
    int? NumeroActa,
    int? ConstruccionId,
    string? Construccion,
    decimal? Impacto,
    int? OrdenCompraId = null,
    int? FacturaId = null);

public sealed record CalidadDatosDto(
    decimal PctMaterialesConPrecio,
    int MaterialesUnProveedor,
    int LineasSinMaterial,
    int ActasSinObservacion);

public sealed record DashboardDto(
    FiltroDashboard Filtro,
    DateOnly DesdeAnterior,
    DateOnly HastaAnterior,
    IReadOnlyList<KpiDto> Kpis,
    IReadOnlyList<PuntoMensualDto> Tendencia,
    IReadOnlyList<RankingDto> TopConstrucciones,
    IReadOnlyList<RankingDto> Contratistas,
    IReadOnlyList<RankingDto> Conceptos,
    IReadOnlyList<RankingDto> Arquitectos,
    IReadOnlyList<RankingDto> Revisores,
    IReadOnlyDictionary<string, int> AlertasPorSeveridad,
    IReadOnlyList<AlertaDto> AlertasTop,
    CalidadDatosDto Calidad);

public sealed record PaginaAlertasDto(IReadOnlyList<AlertaDto> Alertas, int Total, int Pagina, int Tamano);

public sealed record LineaParaAlerta(
    int Id,
    int NumeroActa,
    DateOnly FechaInicial,
    DateOnly FechaFinal,
    int ContratistaId,
    string Contratista,
    int ConstruccionId,
    string Construccion,
    int ConceptoId,
    string Concepto,
    int? UnidadMedidaId,
    int? InsumoId,
    string? Insumo,
    decimal Cantidad,
    decimal Precio,
    decimal Subtotal);

public sealed record PrecioProveedor(int InsumoId, decimal PrecioMinimo, string ProveedorMasBarato);

public sealed record ObraActividad(int Id, string Nombre, DateOnly? UltimaFechaFinal);

public sealed record LineaContraPresupuesto(
    int? NumeroActa,
    int ConstruccionId,
    string Construccion,
    string Codigo,
    decimal PrecioActa,
    decimal PrecioPresupuesto,
    decimal CantidadActa,
    decimal CantidadPresupuesto,
    decimal CantidadEjecutada,
    bool NoPresupuestado = false,
    string? MotivoNoPresupuestado = null);

public sealed record CobroMaterial(
    int ConstruccionId,
    string Construccion,
    int InsumoId,
    string Insumo,
    decimal Subtotal,
    bool Aprobada,
    bool EsMaterial);

public sealed record RecepcionConforme(int ConstruccionId, int InsumoId, decimal Valor);

public sealed record OcEmitidaSinRecepcion(
    int OrdenCompraId,
    int Numero,
    int ConstruccionId,
    string Construccion,
    string Proveedor,
    decimal Subtotal,
    DateOnly? FechaEntrega,
    DateOnly? EmitidaEnLocal);

public sealed record LineaRecibidoSinFacturar(
    int OrdenCompraId,
    int Numero,
    int ConstruccionId,
    string Construccion,
    int OrdenCompraDetalleId,
    string Insumo,
    decimal CantidadPendiente,
    decimal PrecioPactado,
    DateOnly FechaSoporte);

public sealed record FacturaPendienteDecision(
    int FacturaId,
    string Numero,
    int ConstruccionId,
    string Construccion,
    bool EsRechazadaPendienteSoporte,
    DateOnly FechaReferencia,
    decimal Impacto);

public sealed record OcParcialDetenida(
    int OrdenCompraId,
    int Numero,
    int ConstruccionId,
    string Construccion,
    DateOnly UltimaRecepcion,
    decimal SaldoValor);

public sealed record LineaRechazoSinReposicion(
    int OrdenCompraId,
    int Numero,
    int ConstruccionId,
    string Construccion,
    string Insumo,
    decimal CantidadRechazada,
    decimal PrecioPactado,
    DateOnly FechaSoporte,
    bool TieneReposicionOAjuste);

public sealed record ActaRegistro(
    int NumeroActa,
    DateOnly FechaFinal,
    DateOnly FechaRegistroLocal,
    string Contratista,
    int? ConstruccionId,
    string? Construccion);
