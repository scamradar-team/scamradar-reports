using Microsoft.EntityFrameworkCore;
using Npgsql;
using ScamRadar.Reports.Api.Data;

namespace ScamRadar.Reports.Api.Services;

public static class DatabaseMigrationRunner
{
    private const int MaxAttempts = 10;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(2);

    public static async Task ApplyAsync(
        IServiceProvider services,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ReportsDbContext>();
        Exception? lastFailure = null;

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            var canConnect = false;
            try
            {
                canConnect = await database.Database.CanConnectAsync(cancellationToken);
            }
            catch (NpgsqlException exception)
            {
                lastFailure = exception;
            }
            catch (TimeoutException exception)
            {
                lastFailure = exception;
            }

            if (canConnect)
            {
                await database.Database.MigrateAsync(cancellationToken);
                logger.LogInformation("Reports database migrations completed.");
                return;
            }

            logger.LogWarning(
                "PostgreSQL is not ready for reports migrations (attempt {Attempt}/{MaxAttempts}).",
                attempt,
                MaxAttempts);
            if (attempt < MaxAttempts)
            {
                await Task.Delay(RetryDelay, cancellationToken);
            }
        }

        throw new InvalidOperationException(
            $"PostgreSQL was unavailable after {MaxAttempts} migration connection attempts.",
            lastFailure);
    }
}
