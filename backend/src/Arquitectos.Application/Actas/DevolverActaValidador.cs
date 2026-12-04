using FluentValidation;

namespace Arquitectos.Application.Actas;

public sealed class DevolverActaValidador : AbstractValidator<DevolverActaSolicitud>
{
    public DevolverActaValidador()
    {
        RuleFor(solicitud => solicitud.Comentario)
            .Must(comentario => comentario.Trim().Length >= 10)
            .WithMessage(CrearActaValidador.MensajeComentario);
        RuleFor(solicitud => solicitud.Comentario)
            .Must(comentario => comentario.Trim().Length <= 500)
            .WithMessage("El comentario no puede superar 500 caracteres.");
    }
}
