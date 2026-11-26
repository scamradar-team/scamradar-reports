using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using ScamRadar.Reports.Api.Models;
using ScamRadar.Reports.Api.Security;

namespace ScamRadar.Reports.Api.Services;

public sealed partial class ReportWorkflow
{
    public async Task<Report> ReviewAsync(string id, ReportReviewStatus decision, string reason, int expectedVersion,
        ServerCallContext context, bool legacy = false)
    {
        var caller = identity.Require(context, administrator: true);
        var reportId = ParseId(id);
        if (decision is not (ReportReviewStatus.Validated or ReportReviewStatus.Discarded) ||
            string.IsNullOrWhiteSpace(reason) || reason.Length > 2000 || (!legacy && expectedVersion < 1))
            throw Error(StatusCode.InvalidArgument, "La decisión, motivo o versión no son válidos.");
        reason = reason.Trim();
        var report = await database.Reports.Include(item => item.Reviews)
            .SingleOrDefaultAsync(item => item.Id == reportId, context.CancellationToken)
            ?? throw Error(StatusCode.NotFound, "El reporte no está disponible.");
        if (report.Status != ReportReviewStatus.Pending)
        {
            if (!MatchesReview(report, caller, decision, reason, expectedVersion, legacy))
                throw Error(StatusCode.Aborted, "El reporte ya fue revisado.");
        }
        else
        {
            if (!legacy && report.Version != expectedVersion)
                throw Error(StatusCode.Aborted, "La versión del reporte cambió.");
            var now = DatabaseTime();
            var review = new ReportReview
            {
                Id = Guid.NewGuid(), ReportId = report.Id, ReviewerId = caller.SubjectId,
                Decision = decision, Reason = reason, ReviewedAt = now, PreviousVersion = report.Version
            };
            report.Reviews.Add(review);
            report.Status = decision;
            report.Version++;
            report.ReviewReason = reason;
            report.ReviewedAt = now;
            if (decision == ReportReviewStatus.Validated)
                database.ReportOutbox.Add(new ReportOutboxEvent
                {
                    EventId = Guid.NewGuid(), ReportId = report.Id, Domain = report.Domain,
                    CorrelationId = caller.CorrelationId, OccurredAt = now
                });
            try { await database.SaveChangesAsync(context.CancellationToken); }
            catch (DbUpdateException error) when (error is DbUpdateConcurrencyException ||
                error.InnerException is Npgsql.PostgresException
                    { SqlState: "23505", ConstraintName: "ix_report_reviews_report" or "ix_report_outbox_report" })
            {
                database.ChangeTracker.Clear();
                report = await database.Reports.Include(item => item.Reviews)
                    .SingleOrDefaultAsync(item => item.Id == reportId, context.CancellationToken)
                    ?? throw Error(StatusCode.NotFound, "El reporte no está disponible.");
                if (!MatchesReview(report, caller, decision, reason, expectedVersion, legacy))
                    throw Error(StatusCode.Aborted, "El reporte fue revisado por otra solicitud.");
            }
        }
        if (decision == ReportReviewStatus.Validated &&
            !await dispatcher.DeliverAsync(report.Id, context.CancellationToken))
            throw Error(StatusCode.Unavailable, "La revisión está guardada; su evento sigue pendiente de entrega.");
        return report;
    }

    private static bool MatchesReview(Report report, CallerIdentity caller, ReportReviewStatus decision,
        string reason, int expectedVersion, bool legacy)
    {
        var previous = report.Reviews.SingleOrDefault();
        return previous is not null && previous.Decision == decision && previous.Reason == reason &&
            previous.ReviewerId == caller.SubjectId && (legacy || previous.PreviousVersion == expectedVersion);
    }
}
