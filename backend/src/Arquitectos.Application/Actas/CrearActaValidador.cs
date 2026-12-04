using System.Globalization;
using Arquitectos.Domain.Entidades;
using FluentValidation;

namespace Arquitectos.Application.Actas;

public sealed class CrearActaValidador : AbstractValidator<CrearActaSolicitud>
{
    public const string MensajeArquitecto = "Debe seleccionar el arquitecto.";

    public const string MensajeRevisor = "Debe seleccionar el revisor.";

    public const string MensajeContratista = "Debe seleccionar el contratista.";

    public const string MensajeConstruccion = "Debe seleccionar la construcción del ítem.";

    public const string MensajeConcepto = "Debe seleccionar el concepto del ítem.";

    public const string MensajeUnidad = "Debe seleccionar la unidad de medida del ítem.";

    public const string MensajeCantidad = "Debe indicar la cantidad del ítem.";

    public const string MensajePrecio = "Debe indicar el precio del ítem.";

    public const string MensajeJustificacionPrecio = "El precio supera la referencia en {0:N1} %. Indique la justificación.";

    public const string MensajeJustificacionLarga = "La justificación no puede superar 300 caracteres.";

    public static string TextoJustificacionPrecio(decimal porcentaje) =>
        string.Format(CultureInfo.CurrentCulture, MensajeJustificacionPrecio, porcentaje);

    public const string MensajeDescripcion = "Debe indicar la descripción del ítem.";

    public const string MensajeDescripcionLarga = "La descripción no puede superar 500 caracteres.";

    public const string MensajeInsumo = "Debe seleccionar un insumo válido.";

    public const string MensajePresupuesto = "El ítem de presupuesto no pertenece a la construcción o el presupuesto no está aprobado.";

    public const string MensajeItemPresupuestoRequerido = "La obra tiene presupuesto aprobado. Seleccione el ítem o marque la línea como no presupuestada.";

    public const string MensajeMotivoNoPresupuestado = "Indique por qué la línea no está en el presupuesto.";

    public const string MensajeMotivoNoPresupuestadoLargo = "El motivo no puede superar 300 caracteres.";

    public const string MensajeLineaAjena = "No puede modificar un ítem de otro perfil.";

    public const string MensajeSoloRevisor = "Solo el revisor puede aprobar o rechazar ítems.";

    public const string MensajeRevisorNoEdita = "El revisor no puede modificar ni eliminar ítems.";

    public const string MensajeConflictoLinea = "Otra persona modificó esta línea.";

    public const string MensajeItemAjeno = "Hay un ítem que no pertenece al acta.";

    public const string MensajeFechas = "La fecha final debe ser mayor o igual que la fecha inicial.";

    public const string MensajeRevisorAgrega = "El revisor no puede agregar ítems.";

    public const string MensajeEnRevision = "El acta está en revisión. No se pueden modificar ítems.";

    public const string MensajeRevisada = "El acta ya fue revisada; pídale al revisor o al administrador que la devuelva para editarla. No se pueden modificar ítems.";

    public const string MensajeCerrada = "El acta está cerrada. No se pueden modificar ítems.";

    public static string MensajeNoModificar(EtapaActa etapa) => etapa switch
    {
        EtapaActa.Revisada => MensajeRevisada,
        EtapaActa.Cerrada => MensajeCerrada,
        _ => MensajeEnRevision,
    };

    public const string MensajeNoEnRevision = "El acta no está en revisión.";

    public const string MensajeSinItems = "El acta no tiene ítems.";

    public const string MensajeSoloRevisada = "Solo se cierra un acta revisada.";

    public const string MensajeComentario = "El comentario debe tener al menos 10 caracteres.";

    public static string MensajePendientes(int cantidad) => $"Quedan {cantidad} ítems sin revisar.";

    public CrearActaValidador()
    {
        RuleFor(acta => acta.ArquitectoId).GreaterThan(0).WithMessage(MensajeArquitecto);
        RuleFor(acta => acta.RevisorId).GreaterThan(0).WithMessage(MensajeRevisor);
        RuleFor(acta => acta.ContratistaId).GreaterThan(0).WithMessage(MensajeContratista);

        RuleFor(acta => acta.FechaFinal)
            .GreaterThanOrEqualTo(acta => acta.FechaInicial)
            .WithMessage(MensajeFechas);

        RuleFor(acta => acta.Observacion)
            .MaximumLength(1000)
            .WithMessage("La observación no puede superar 1000 caracteres.");

        RuleForEach(acta => acta.Detalles).ChildRules(linea =>
        {
            linea.RuleFor(item => item.ConstruccionId).GreaterThan(0).WithMessage(MensajeConstruccion);
            linea.RuleFor(item => item.ConceptoId).GreaterThan(0).WithMessage(MensajeConcepto);
            linea.RuleFor(item => item.UnidadMedidaId)
                .Must(id => id is null or > 0)
                .WithMessage(MensajeUnidad);
            linea.RuleFor(item => item.InsumoId)
                .Must(id => id is null or > 0)
                .WithMessage(MensajeInsumo);
            linea.RuleFor(item => item.Cantidad).GreaterThan(0).WithMessage(MensajeCantidad);
            linea.RuleFor(item => item.Precio).GreaterThanOrEqualTo(0).WithMessage(MensajePrecio);
            linea.RuleFor(item => item.Descripcion)
                .MaximumLength(500)
                .WithMessage(MensajeDescripcionLarga);
        });
    }
}
