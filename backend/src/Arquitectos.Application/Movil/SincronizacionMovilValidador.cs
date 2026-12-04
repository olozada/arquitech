using Arquitectos.Domain.Entidades;
using FluentValidation;

namespace Arquitectos.Application.Movil;

public sealed class SincronizacionMovilValidador : AbstractValidator<SincronizacionMovilSolicitud>
{
    public static readonly string[] Tipos = ["AgregarLinea", "EditarLinea", "EliminarLinea", "RevisarLinea", "RegistrarRecepcion"];

    private static readonly string[] TiposActa = ["AgregarLinea", "EditarLinea", "EliminarLinea", "RevisarLinea"];

    public SincronizacionMovilValidador()
    {
        RuleFor(solicitud => solicitud.DispositivoId)
            .NotEmpty()
            .WithMessage("Debe indicar el dispositivo.");
        RuleFor(solicitud => solicitud.VersionEsquema)
            .Equal(4)
            .WithMessage("Debe indicar la versión del esquema.");
        RuleFor(solicitud => solicitud.Operaciones)
            .NotNull()
            .WithMessage("Debe indicar las operaciones.");
        RuleForEach(solicitud => solicitud.Operaciones).ChildRules(operacion =>
        {
            operacion.RuleFor(item => item.IdOperacion)
                .NotEmpty()
                .WithMessage("Debe indicar el identificador de la operación.");
            operacion.RuleFor(item => item.Secuencia)
                .GreaterThan(0)
                .WithMessage("La secuencia debe ser mayor que cero.");
            operacion.RuleFor(item => item.Tipo)
                .Must(tipo => Tipos.Contains(tipo))
                .WithMessage("El tipo de operación no es válido.");
            operacion.When(item => TiposActa.Contains(item.Tipo), () =>
            {
                operacion.RuleFor(item => item.NumeroActa)
                    .GreaterThan(0)
                    .WithMessage("Debe indicar el acta.");
            });
            operacion.When(item => item.Tipo == "RegistrarRecepcion", () =>
            {
                operacion.RuleFor(item => item.Recepcion)
                    .NotNull()
                    .WithMessage("Debe indicar la recepción.");
                operacion.When(item => item.Recepcion is not null, () =>
                {
                    operacion.RuleFor(item => item.Recepcion!.IdCliente)
                        .NotEmpty()
                        .WithMessage("Debe indicar el identificador de la recepción.");
                    operacion.RuleFor(item => item.Recepcion!.OrdenCompraId)
                        .GreaterThan(0)
                        .WithMessage("Debe indicar la orden de compra.");
                    operacion.RuleFor(item => item.Recepcion!.NumeroSoporte)
                        .NotEmpty()
                        .WithMessage("Debe indicar el número del soporte.")
                        .MaximumLength(40)
                        .WithMessage("El número del soporte no puede superar 40 caracteres.");
                    operacion.RuleFor(item => item.Recepcion!.FechaSoporte)
                        .Must(fecha => fecha != default && fecha <= DateOnly.FromDateTime(DateTime.UtcNow))
                        .WithMessage("La fecha del soporte no es válida.");
                    operacion.RuleFor(item => item.Recepcion!.Lineas)
                        .Must(lineas => lineas.Count >= 1)
                        .WithMessage("Debe indicar las cantidades recibidas.");
                    operacion.RuleForEach(item => item.Recepcion!.Lineas).ChildRules(linea =>
                    {
                        linea.RuleFor(item => item.CantidadConforme)
                            .GreaterThanOrEqualTo(0)
                            .WithMessage("Las cantidades no pueden ser negativas.");
                        linea.RuleFor(item => item.CantidadRechazada)
                            .GreaterThanOrEqualTo(0)
                            .WithMessage("Las cantidades no pueden ser negativas.");
                        linea.RuleFor(item => item)
                            .Must(item => item.CantidadConforme + item.CantidadRechazada > 0)
                            .WithMessage("Cada línea debe tener una cantidad.");
                        linea.RuleFor(item => item)
                            .Must(item => item.CantidadRechazada <= 0 || item.MotivoRechazo != MotivoRechazoRecepcion.Ninguno)
                            .WithMessage("Debe indicar el motivo del rechazo.");
                    });
                });
            });
            operacion.When(item => item.Tipo == "AgregarLinea", () =>
            {
                operacion.RuleFor(item => item.IdCliente)
                    .NotEmpty()
                    .WithMessage("Debe indicar el identificador de la línea.");
                operacion.RuleFor(item => item.Linea)
                    .NotNull()
                    .WithMessage("Debe indicar la línea.");
            });
            operacion.When(item => item.Tipo == "EditarLinea", () =>
            {
                operacion.RuleFor(item => item.Linea)
                    .NotNull()
                    .WithMessage("Debe indicar la línea.");
                operacion.RuleFor(item => item)
                    .Must(item => item.LineaId is > 0 || item.IdCliente is not null)
                    .WithMessage("Debe indicar la línea.");
            });
            operacion.When(item => item.Tipo is "EliminarLinea" or "RevisarLinea", () =>
            {
                operacion.RuleFor(item => item)
                    .Must(item => item.LineaId is > 0 || item.IdCliente is not null)
                    .WithMessage("Debe indicar la línea.");
            });
            operacion.When(item => item.Tipo == "RevisarLinea", () =>
            {
                operacion.RuleFor(item => item.Aprobado)
                    .NotNull()
                    .WithMessage("Debe indicar si la línea queda aprobada.");
            });
        });
    }
}
