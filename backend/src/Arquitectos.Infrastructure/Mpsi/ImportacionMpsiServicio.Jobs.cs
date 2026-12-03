using System.Data;
using Arquitectos.Application.Mpsi;
using Arquitectos.Domain.Mpsi;
using Microsoft.EntityFrameworkCore;
using RegistroAuditoria = Arquitectos.Domain.Entidades.Auditoria;

namespace Arquitectos.Infrastructure.Mpsi;

public sealed partial class ImportacionMpsiServicio
{
    public async Task RecuperarAsync(CancellationToken cancellationToken)
    {
        var ahora = DateTime.UtcNow;
        var corriendo = await _contexto.Set<ProcessingJob>()
            .Where(job => job.Status == JobStatus.Running)
            .ToListAsync(cancellationToken);
        foreach (var job in corriendo)
        {
            MaquinaJob.RecuperarLease(job, ahora);
        }

        await _contexto.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> EjecutarSiguienteAsync(CancellationToken cancellationToken)
    {
        var id = await TomarAsync(cancellationToken);
        if (id is null)
        {
            return false;
        }

        await EjecutarAsync(id.Value, cancellationToken);
        return true;
    }

    private async Task<int?> TomarAsync(CancellationToken cancellationToken)
    {
        if (_contexto.Database.ProviderName?.Contains("SqlServer", StringComparison.Ordinal) == true)
        {
            return await TomarSqlServerAsync(cancellationToken);
        }

        var ahora = DateTime.UtcNow;
        await using var transaccion = await _contexto.Database.BeginTransactionAsync(cancellationToken);
        var job = await _contexto.Set<ProcessingJob>()
            .Where(item =>
                (item.Status == JobStatus.Queued && (item.NextAttemptAt == null || item.NextAttemptAt <= ahora))
                || (item.Status == JobStatus.Running && item.LeaseExpiresAt < ahora))
            .OrderBy(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (job is null)
        {
            await transaccion.CommitAsync(cancellationToken);
            return null;
        }

        job.Status = JobStatus.Running;
        job.Attempts++;
        job.LockedBy = Environment.MachineName;
        job.LockedAt = ahora;
        job.LeaseExpiresAt = ahora.AddMinutes(10);
        await _contexto.SaveChangesAsync(cancellationToken);
        await transaccion.CommitAsync(cancellationToken);
        return job.Id;
    }

    private async Task<int?> TomarSqlServerAsync(CancellationToken cancellationToken)
    {
        var conexion = _contexto.Database.GetDbConnection();
        if (conexion.State != ConnectionState.Open)
        {
            await conexion.OpenAsync(cancellationToken);
        }

        await using var comando = conexion.CreateCommand();
        comando.CommandText = MaquinaJob.ReclamoSqlServer;
        var corriendo = comando.CreateParameter();
        corriendo.ParameterName = "@corriendo";
        corriendo.Value = (int)JobStatus.Running;
        var encolado = comando.CreateParameter();
        encolado.ParameterName = "@encolado";
        encolado.Value = (int)JobStatus.Queued;
        var dueno = comando.CreateParameter();
        dueno.ParameterName = "@dueno";
        dueno.Value = Environment.MachineName;
        comando.Parameters.Add(corriendo);
        comando.Parameters.Add(encolado);
        comando.Parameters.Add(dueno);
        var escalar = await comando.ExecuteScalarAsync(cancellationToken);
        return escalar is null or DBNull ? null : Convert.ToInt32(escalar, System.Globalization.CultureInfo.InvariantCulture);
    }

    private async Task EjecutarAsync(int jobId, CancellationToken cancellationToken)
    {
        _contexto.ChangeTracker.Clear();
        var job = await _contexto.Set<ProcessingJob>().FirstAsync(item => item.Id == jobId, cancellationToken);
        if (job.JobType == JobType.MatchRun)
        {
            await EjecutarCorridaAsync(job, cancellationToken);
            return;
        }

        var lote = await _contexto.Set<ImportBatch>().FirstAsync(item => item.Id == job.TargetId, cancellationToken);
        var loteId = lote.Id;
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (_opciones.LoteMinutos <= 0)
        {
            limite.Cancel();
        }
        else
        {
            limite.CancelAfter(TimeSpan.FromMinutes(_opciones.LoteMinutos));
        }

        try
        {
            if (limite.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException("TIMEOUT");
            }

            var ocupado = await _contexto.Set<ImportBatch>().AnyAsync(
                item => item.SupplierId == lote.SupplierId && item.Id != lote.Id && item.Status == ImportBatchStatus.Processing,
                limite.Token);
            if (ocupado)
            {
                job.Attempts = Math.Max(0, job.Attempts - 1);
                job.Status = JobStatus.Queued;
                job.NextAttemptAt = DateTime.UtcNow.Add(MaquinaJob.Espera(Math.Max(job.Attempts, 1)));
                job.LockedBy = null;
                await _contexto.SaveChangesAsync(cancellationToken);
                return;
            }

            if (lote.Status == ImportBatchStatus.Duplicate)
            {
                job.Status = JobStatus.Succeeded;
                job.CompletedAt = DateTime.UtcNow;
                await _contexto.SaveChangesAsync(cancellationToken);
                return;
            }

            lote.Status = ImportBatchStatus.Processing;
            await _contexto.SaveChangesAsync(limite.Token);
            var version = await _contexto.Set<CatalogState>().Select(estado => estado.NormalizationVersion).FirstAsync(limite.Token);
            var filas = await _contexto.Set<ImportRow>().Include(fila => fila.Result)
                .Where(fila => fila.ImportBatchId == lote.Id)
                .OrderBy(fila => fila.RowNumber)
                .ToListAsync(limite.Token);
            var procesadas = 0;
            foreach (var fila in filas)
            {
                limite.Token.ThrowIfCancellationRequested();
                if (fila.Result is null || fila.Result.ValidationStatus != ValidationStatus.Valid || fila.Result.SupplierProductId is not null)
                {
                    continue;
                }

                if (fila.Result.ConfirmationStatus == ConfirmationStatus.Pending)
                {
                    continue;
                }

                await AplicarFilaAsync(lote, fila, version, limite.Token);
                procesadas++;
                if (procesadas % 25 == 0)
                {
                    job.LeaseExpiresAt = DateTime.UtcNow.AddMinutes(10);
                    await _contexto.SaveChangesAsync(limite.Token);
                }
            }

            lote.Status = ImportBatchStatus.Completed;
            job.Status = JobStatus.Succeeded;
            job.CompletedAt = DateTime.UtcNow;
            await _contexto.SaveChangesAsync(cancellationToken);
        }
        catch (Exception excepcion) when (EsLimite(excepcion, cancellationToken))
        {
            await RegistrarFalloAsync(jobId, loteId, datos: true, "TIMEOUT", cancellationToken);
        }
        catch (Exception excepcion) when (excepcion is InvalidOperationException or ArgumentException)
        {
            await RegistrarFalloAsync(jobId, loteId, datos: true, Recortar(excepcion.Message, 500), cancellationToken);
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            await RegistrarFalloAsync(jobId, loteId, datos: false, excepcion.GetType().Name, cancellationToken);
        }
    }

    public async Task<ResultadoMpsi<LoteImportacionDto>> ReintentarAsync(int id, int usuarioId, CancellationToken cancellationToken)
    {
        var lote = await _contexto.Set<ImportBatch>().FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (lote is null)
        {
            return ResultadoMpsi<LoteImportacionDto>.NoEncontrado("El lote no existe.");
        }

        var job = await _contexto.Set<ProcessingJob>()
            .Where(item => item.JobType == JobType.ImportBatch && item.TargetId == lote.Id)
            .OrderByDescending(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (job is null || job.Status != JobStatus.FailedFatal)
        {
            return ResultadoMpsi<LoteImportacionDto>.Conflicto("Solo se reintenta un trabajo fallido de forma definitiva.");
        }

        MaquinaJob.Reintentar(job);
        if (lote.Status == ImportBatchStatus.Failed)
        {
            lote.Status = ImportBatchStatus.Ready;
            lote.ErrorSummary = null;
        }

        _contexto.Set<RegistroAuditoria>().Add(new RegistroAuditoria
        {
            Fecha = DateTime.UtcNow,
            UsuarioId = usuarioId,
            Entidad = "mpsi.ProcessingJob",
            EntidadId = job.Id.ToString(),
            Accion = AuditoriaMpsi.Accion(OperacionMpsi.ReintentoManual),
            CambiosJson = AuditoriaMpsi.Cambios(OperacionMpsi.ReintentoManual, lote.CorrelationId ?? lote.Id.ToString()),
            Origen = "web"
        });
        await _contexto.SaveChangesAsync(cancellationToken);
        return ResultadoMpsi<LoteImportacionDto>.Ok(new LoteImportacionDto(
            lote.Id, lote.SupplierId, lote.OriginalFileName, lote.FileHash, lote.SheetName, lote.Status,
            lote.TotalRows, lote.ValidRows, lote.ErrorRows, lote.DuplicateRows, lote.SkippedRows, lote.ErrorSummary));
    }

    private async Task RegistrarFalloAsync(int jobId, int loteId, bool datos, string error, CancellationToken cancellationToken)
    {
        _contexto.ChangeTracker.Clear();
        var job = await _contexto.Set<ProcessingJob>().FirstAsync(item => item.Id == jobId, cancellationToken);
        var lote = await _contexto.Set<ImportBatch>().FirstAsync(item => item.Id == loteId, cancellationToken);
        if (datos)
        {
            lote.Status = ImportBatchStatus.Failed;
            lote.ErrorSummary = Recortar(error, 1000);
            MaquinaJob.FalloDatos(job, Recortar(error, 500));
        }
        else
        {
            MaquinaJob.FalloInfraestructura(job, DateTime.UtcNow, Recortar(error, 500));
            if (job.Status == JobStatus.FailedFatal)
            {
                lote.Status = ImportBatchStatus.Failed;
                lote.ErrorSummary = Recortar(error, 1000);
            }
            else
            {
                lote.Status = ImportBatchStatus.Ready;
            }
        }

        await _contexto.SaveChangesAsync(cancellationToken);
    }

    private static string Recortar(string texto, int maximo) =>
        texto.Length <= maximo ? texto : texto[..maximo];

    private static bool EsLimite(Exception excepcion, CancellationToken cancellationToken) =>
        excepcion is TimeoutException
        || (excepcion is OperationCanceledException && !cancellationToken.IsCancellationRequested);
}
