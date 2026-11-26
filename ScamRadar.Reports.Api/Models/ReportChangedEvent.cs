namespace ScamRadar.Reports.Api.Models;

public sealed record ReportChangedEvent(
    Guid EventId,
    Guid ReportId,
    string Domain,
    ReportReviewStatus Status,
    DateTime ChangedAt,
    string[] EvidenceReferences,
    string? CorrelationId = null);
