using Arquitectos.Domain.Mpsi;

namespace Arquitectos.Application.Mpsi;

public static class MaquinaJob
{
    public const string ReclamoSqlServer = """
        UPDATE TOP (1) mpsi.ProcessingJob WITH (UPDLOCK, READPAST, ROWLOCK)
        SET Status = @corriendo,
            Attempts = Attempts + 1,
            LockedBy = @dueno,
            LockedAt = SYSUTCDATETIME(),
            LeaseExpiresAt = DATEADD(minute, 10, SYSUTCDATETIME())
        OUTPUT INSERTED.Id
        WHERE (Status = @encolado AND (NextAttemptAt IS NULL OR NextAttemptAt <= SYSUTCDATETIME()))
           OR (Status = @corriendo AND LeaseExpiresAt < SYSUTCDATETIME())
        """;

    public static bool Elegible(ProcessingJob job, DateTime ahora) =>
        (job.Status == JobStatus.Queued && (job.NextAttemptAt is null || job.NextAttemptAt <= ahora))
        || (job.Status == JobStatus.Running && job.LeaseExpiresAt < ahora);

    public static TimeSpan Espera(int intentos) => intentos switch
    {
        <= 1 => TimeSpan.FromSeconds(30),
        2 => TimeSpan.FromMinutes(2),
        _ => TimeSpan.FromMinutes(10)
    };

    public static void FalloDatos(ProcessingJob job, string error)
    {
        job.Status = JobStatus.FailedFatal;
        job.LastError = error;
        job.CompletedAt = DateTime.UtcNow;
    }

    public static void FalloInfraestructura(ProcessingJob job, DateTime ahora, string error)
    {
        job.LastError = error;
        if (job.Attempts < job.MaxAttempts)
        {
            job.Status = JobStatus.Queued;
            job.NextAttemptAt = ahora.Add(Espera(job.Attempts));
        }
        else
        {
            job.Status = JobStatus.FailedFatal;
            job.CompletedAt = ahora;
        }
    }

    public static void RecuperarLease(ProcessingJob job, DateTime ahora)
    {
        if (job.Status != JobStatus.Running || job.LeaseExpiresAt is null || job.LeaseExpiresAt >= ahora)
        {
            return;
        }

        if (job.Attempts < job.MaxAttempts)
        {
            job.Status = JobStatus.Queued;
            job.NextAttemptAt = null;
            job.LockedBy = null;
        }
        else
        {
            job.Status = JobStatus.FailedFatal;
            job.CompletedAt = ahora;
        }
    }

    public static void Reintentar(ProcessingJob job)
    {
        job.Status = JobStatus.Queued;
        job.Attempts = 0;
        job.NextAttemptAt = null;
        job.LockedBy = null;
        job.LastError = null;
        job.CompletedAt = null;
    }
}
