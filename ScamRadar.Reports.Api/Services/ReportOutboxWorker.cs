using Microsoft.EntityFrameworkCore;
using ScamRadar.Reports.Api.Data;

namespace ScamRadar.Reports.Api.Services;

public sealed class ReportOutboxWorker(IServiceScopeFactory scopes, ILogger<ReportOutboxWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var database = scope.ServiceProvider.GetRequiredService<ReportsDbContext>();
                var now = DateTime.UtcNow;
                var ids = await database.ReportOutbox.AsNoTracking()
                    .Where(item => item.PublishedAt == null && item.Attempts < ReportOutboxDispatcher.MaximumAttempts &&
                        (item.NextAttemptAt == null || item.NextAttemptAt <= now))
                    .OrderBy(item => item.OccurredAt).Take(20).Select(item => item.ReportId).ToListAsync(stoppingToken);
                foreach (var id in ids)
                    await scope.ServiceProvider.GetRequiredService<ReportOutboxDispatcher>().DeliverAsync(id, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception)
            {
                logger.LogWarning("No se pudo procesar la bandeja de eventos pendientes.");
            }
            try { await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
