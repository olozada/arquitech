namespace Arquitectos.Domain.Entidades;

public enum EtapaActa : byte
{
    Borrador = 1,
    EnRevision = 2,
    Revisada = 3,
    Cerrada = 4
}

public class Acta
{
    public int NumeroActa { get; set; }

    public DateOnly FechaInicial { get; set; }

    public DateOnly FechaFinal { get; set; }

    public int ArquitectoId { get; set; }

    public int RevisorId { get; set; }

    public int ContratistaId { get; set; }

    public string? Observacion { get; set; }

    public EtapaActa Etapa { get; set; } = EtapaActa.Borrador;

    public string? ComentarioDevolucion { get; set; }

    /// <summary>Derivada de <see cref="Etapa"/>. No es columna: la migración la elimina.</summary>
    public bool Cerrada => Etapa == EtapaActa.Cerrada;

    public byte[] RowVersion { get; set; } = [];

    public DateTime? ModificadaEn { get; set; }

    public DateTime FechaRegistro { get; set; }

    public int? UsuarioRegistroId { get; set; }

    public Arquitecto Arquitecto { get; set; } = null!;

    public Revisor Revisor { get; set; } = null!;

    public Contratista Contratista { get; set; } = null!;

    public Usuario? UsuarioRegistro { get; set; }

    public ICollection<ActaDetalle> Detalles { get; set; } = new List<ActaDetalle>();
}

public class ActaDetalle
{
    public int Id { get; set; }

    public int NumeroActa { get; set; }

    public int ConstruccionId { get; set; }

    public int ConceptoId { get; set; }

    public int? UnidadMedidaId { get; set; }

    public int? InsumoId { get; set; }

    public decimal Cantidad { get; set; }

    public decimal Precio { get; set; }

    public string Descripcion { get; set; } = "";

    public string? JustificacionPrecio { get; set; }

    public decimal Subtotal { get; set; }

    public int TipoUsuarioId { get; set; }

    /// <summary>null = pendiente de revisión; true = aprobada; false = rechazada.</summary>
    public bool? Aprobado { get; set; }

    public int? RevisadaPorId { get; set; }

    public DateTime? RevisadaEn { get; set; }

    public int? PresupuestoItemId { get; set; }

    public bool NoPresupuestado { get; set; }

    public string? MotivoNoPresupuestado { get; set; }

    public Guid? IdCliente { get; set; }

    public byte[] RowVersion { get; set; } = [];

    public Acta Acta { get; set; } = null!;

    public TipoUsuario TipoUsuario { get; set; } = null!;

    public Construccion Construccion { get; set; } = null!;

    public Concepto Concepto { get; set; } = null!;

    public UnidadMedida? UnidadMedida { get; set; }

    public Insumo? Insumo { get; set; }

    public PresupuestoItem? PresupuestoItem { get; set; }

    public Usuario? RevisadaPor { get; set; }
}
