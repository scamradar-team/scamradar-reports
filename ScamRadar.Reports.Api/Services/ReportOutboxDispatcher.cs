using Microsoft.EntityFrameworkCore;
using ScamRadar.Reports.Api.Data;
using ScamRadar.Reports.Api.Models;

namespace ScamRadar.Reports.Api.Services;

public sealed class ReportOutboxDispatcher(
    ReportsDbContext database, IReportEventPublisher publisher, ILogger<ReportOutboxDispatcher> logger)
{
    public const int MaximumAttempts = 5;

    public async Task<bool> DeliverAsync(Guid reportId, CancellationToken cancellationToken)
    {
        await using var transaction = database.Database.IsRelational()
            ? await database.Database.BeginTransactionAsync(cancellationToken) : null;
        var query = database.Database.IsNpgsql()
            ? database.ReportOutbox.FromSqlInterpolated($"SELECT * FROM report_outbox WHERE report_id = {reportId} FOR UPDATE")
            : database.ReportOutbox.Where(item => item.ReportId == reportId);
        var message = await query.SingleOrDefaultAsync(cancellationToken);
        if (message is not null && database.Database.IsRelational())
            await database.Entry(message).ReloadAsync(cancellationToken);
        if (message is null || message.PublishedAt is not null) return true;
        if (message.Attempts >= MaximumAttempts || message.NextAttemptAt > DateTime.UtcNow) return false;
        message.Attempts++;
        var delivered = false;
        try
        {
            await publisher.PublishAsync(new ReportChangedEvent(message.EventId, message.ReportId, message.Domain,
                ReportReviewStatus.Validated, message.OccurredAt, [], message.CorrelationId), cancellationToken);
            message.PublishedAt = DateTime.UtcNow;
            message.NextAttemptAt = null;
            delivered = true;
        }
        catch (Exception error) when (error is ReportEventTransportException or TimeoutException or InvalidOperationException)
        {
            message.NextAttemptAt = DateTime.UtcNow.AddSeconds(Math.Min(1 << message.Attempts, 60));
            logger.LogWarning("No se confirmó el evento {EventId}; intento {Attempt} de {Maximum}.",
                message.EventId, message.Attempts, MaximumAttempts);
        }
        await database.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return delivered;
    }
}
