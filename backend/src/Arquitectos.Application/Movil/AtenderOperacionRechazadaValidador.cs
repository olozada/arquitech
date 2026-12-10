using FluentValidation;

namespace Arquitectos.Application.Movil;

public sealed class AtenderOperacionRechazadaValidador : AbstractValidator<AtenderOperacionRechazadaSolicitud>
{
    public AtenderOperacionRechazadaValidador()
    {
        RuleFor(s => s.Nota)
            .NotEmpty()
            .WithMessage("La nota es obligatoria.")
            .MinimumLength(10)
            .WithMessage("La nota debe tener al menos 10 caracteres.")
            .MaximumLength(300)
            .WithMessage("La nota no puede superar 300 caracteres.");
    }
}

public sealed class FiltroOperacionesRechazadasValidador : AbstractValidator<FiltroOperacionesRechazadasMovil>
{
    public FiltroOperacionesRechazadasValidador()
    {
        RuleFor(f => f.Pagina).GreaterThan(0).WithMessage("La página debe ser mayor que cero.");
        RuleFor(f => f.Tamano).InclusiveBetween(1, 100).WithMessage("El tamaño de página debe estar entre 1 y 100.");
        RuleFor(f => f)
            .Must(f => f.Desde is null || f.Hasta is null || f.Desde <= f.Hasta)
            .WithMessage("La fecha inicial no puede ser posterior a la final.");
        RuleFor(f => f.UsuarioId)
            .GreaterThan(0)
            .When(f => f.UsuarioId is not null)
            .WithMessage("El usuario no es válido.");
    }
}