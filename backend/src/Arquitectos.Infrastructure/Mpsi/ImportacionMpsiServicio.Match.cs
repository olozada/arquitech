using System.Text.Json;
using Arquitectos.Application.Mpsi;
using Arquitectos.Domain.Mpsi;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Infrastructure.Mpsi;

public sealed partial class ImportacionMpsiServicio
{
    public async Task<int> IniciarCorridaAsync(int usuarioId, string alcance, CancellationToken cancellationToken)
    {
        if (await _contexto.Set<MatchRun>().AnyAsync(item => item.Status == MatchRunStatus.Running, cancellationToken))
        {
            throw new InvalidOperationException("Ya hay una MatchRun en curso.");
        }

        var estado = await _contexto.Set<CatalogState>().FirstAsync(cancellationToken);
        var configuracion = new ConfiguracionMatching();
        var corrida = new MatchRun
        {
            StartedAt = DateTime.UtcNow,
            TriggeredBy = usuarioId,
            Scope = alcance,
            ConfigVersion = estado.ConfigVersion,
            NormalizationVersion = estado.NormalizationVersion,
            ThresholdsJson = JsonSerializer.Serialize(new { high = configuracion.UmbralAlto, review = configuracion.UmbralRevision }),
            WeightsJson = JsonSerializer.Serialize(new
            {
                text = configuracion.PesoTexto,
                attr = configuracion.PesoAtributo,
                tokenSet = configuracion.PesoTokenSet,
                tokenSort = configuracion.PesoTokenSort
            }),
            Status = MatchRunStatus.Running
        };
        _contexto.Set<MatchRun>().Add(corrida);
        await _contexto.SaveChangesAsync(cancellationToken);
        _contexto.Set<ProcessingJob>().Add(new ProcessingJob
        {
            JobType = JobType.MatchRun,
            TargetId = corrida.Id,
            Status = JobStatus.Queued,
            MaxAttempts = 3,
            CreatedAt = DateTime.UtcNow
        });
        await _contexto.SaveChangesAsync(cancellationToken);
        return corrida.Id;
    }

    private async Task EjecutarCorridaAsync(ProcessingJob job, CancellationToken cancellationToken)
    {
        var corrida = await _contexto.Set<MatchRun>().FirstAsync(item => item.Id == job.TargetId, cancellationToken);
        var definiciones = await _contexto.Set<ProductAttributeDefinition>().Where(item => item.IsActive).ToListAsync(cancellationToken);
        var atributos = await _contexto.Set<SupplierProductAttribute>().Include(item => item.Attribute).ToListAsync(cancellationToken);
        var identificadores = await _contexto.Set<SupplierProductIdentifier>().ToListAsync(cancellationToken);
        var productosProveedor = await _contexto.Set<SupplierProduct>().Where(item => item.IsActive).ToListAsync(cancellationToken);
        var referencias = productosProveedor.Select(item => new ReferenciaMatching(
            item.Id,
            item.SupplierId,
            item.CategoryId,
            item.NormalizedDescription ?? item.OriginalDescription,
            item.ApprovalIdentityFingerprint ?? "",
            MappingRules.DesdeAtributosExtraidos(item.CategoryId, AtributosDe(item.Id, atributos), definiciones),
            identificadores.Where(id => id.SupplierProductId == item.Id).ToList())).ToList();
        var valores = await _contexto.Set<ProductAttributeValue>().Include(item => item.Attribute).ToListAsync(cancellationToken);
        var catalogo = await _contexto.Set<Product>().Where(item => item.Status == ProductStatus.Active).ToListAsync(cancellationToken);
        var productos = catalogo.Select(item => new ProductoMatching(
            item.Id,
            item.CategoryId,
            item.Name,
            "",
            MappingRules.DesdeProducto(item.CategoryId, valores.Where(valor => valor.ProductId == item.Id), definiciones))).ToList();
        var rechazos = await _contexto.Set<MatchRejection>().Select(item => new RechazoMatching(
            item.SupplierProductId,
            item.TargetSupplierProductId,
            item.TargetProductId,
            item.SourceApprovalFingerprint,
            item.TargetApprovalFingerprint)).ToListAsync(cancellationToken);
        var resultado = MotorHomologacionMpsi.Ejecutar(referencias, productos, rechazos);
        var ahora = DateTime.UtcNow;
        foreach (var candidato in resultado.Candidatos)
        {
            _contexto.Set<MatchCandidate>().Add(new MatchCandidate
            {
                MatchRunId = corrida.Id,
                SupplierProductId = candidato.OrigenId,
                CandidateSupplierProductId = candidato.DestinoReferenciaId,
                CandidateProductId = candidato.DestinoProductoId,
                RankFromSource = candidato.RangoOrigen,
                RankFromCandidate = candidato.RangoDestino,
                TextScore = candidato.Puntaje.TextScore,
                AttributeScore = candidato.Puntaje.AttributeScore,
                FinalScore = candidato.Puntaje.FinalScore,
                CriticalCompatibility = candidato.Puntaje.Critico,
                PairCompatibility = candidato.Puntaje.Par,
                SuggestedRelation = candidato.Puntaje.Sugerida,
                ConfidenceBand = candidato.Puntaje.Banda,
                ExplanationJson = PuntajeHomologacionMpsi.ExplicacionJson(candidato.Puntaje.Explicacion),
                Status = candidato.Estado,
                EvaluationReason = candidato.Motivo,
                InboxVisibleFromSource = candidato.VisibleOrigen,
                InboxVisibleFromCandidate = candidato.VisibleDestino,
                GeneratedAt = ahora
            });
        }

        foreach (var cluster in resultado.Clusteres)
        {
            var entidad = new MatchCluster
            {
                MatchRunId = corrida.Id,
                CategoryId = cluster.CategoryId,
                ProposedAttributesJson = cluster.AtributosJson,
                ClusterKind = cluster.Tipo,
                MinPairScore = cluster.MinPairScore,
                CompatibilityMatrixJson = cluster.MatrizJson,
                Status = ClusterStatus.Pending
            };
            foreach (var miembro in cluster.Miembros)
            {
                var referencia = productosProveedor.First(item => item.Id == miembro);
                entidad.Members.Add(new MatchClusterMember
                {
                    SupplierProductId = miembro,
                    SupplierId = referencia.SupplierId,
                    MemberStatus = MemberStatus.Proposed,
                    IsOpen = true
                });
            }

            _contexto.Set<MatchCluster>().Add(entidad);
        }

        corrida.Status = MatchRunStatus.Completed;
        corrida.CompletedAt = ahora;
        job.Status = JobStatus.Succeeded;
        job.CompletedAt = ahora;
        await _contexto.SaveChangesAsync(cancellationToken);
    }

    private static IEnumerable<AtributoExtraido> AtributosDe(int supplierProductId, IEnumerable<SupplierProductAttribute> atributos) =>
        atributos.Where(item => item.SupplierProductId == supplierProductId && item.Attribute is not null)
            .Select(item => new AtributoExtraido(
                item.Attribute!.Code,
                item.Attribute.Role,
                item.ValueText,
                item.ValueDecimal,
                item.RawFragment,
                item.ExtractionRule,
                item.Confidence,
                item.IsUnknown));
}
