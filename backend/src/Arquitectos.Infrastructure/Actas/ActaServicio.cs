using System.Globalization;
using System.Linq.Expressions;
using Arquitectos.Application.Actas;
using Arquitectos.Application.Auditoria;
using Arquitectos.Application.Dashboard;
using Arquitectos.Application.Usuarios;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Auditoria;
using Arquitectos.Infrastructure.Dashboard;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Arquitectos.Infrastructure.Actas;

public sealed partial class ActaServicio : IActaServicio
{
    private readonly ArquitectosDbContext _context;
    private readonly IAuditoria _auditoria;
    private readonly IOperacionesLineaActa _operaciones;
    private readonly IReferenciaPrecioServicio _referencias;
    private readonly IDetectorTraslape _traslapes;

    public ActaServicio(
        ArquitectosDbContext context,
        IAuditoria? auditoria = null,
        IOperacionesLineaActa? operaciones = null,
        IReferenciaPrecioServicio? referencias = null,
        IDetectorTraslape? traslapes = null)
    {
        _context = context;
        _auditoria = auditoria ?? SinAuditoria.Instancia;
        _referencias = referencias ?? new ReferenciaPrecioServicio(context, Options.Create(new OpcionesDashboard()));
        _traslapes = traslapes ?? new DetectorTraslape(context);
        _operaciones = operaciones ?? new OperacionesLineaActa(context, _auditoria, _referencias, _traslapes);
    }
}
