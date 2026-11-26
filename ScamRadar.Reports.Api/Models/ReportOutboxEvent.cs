namespace ScamRadar.Reports.Api.Models;

public sealed class ReportOutboxEvent
{
    public Guid EventId { get; set; }
    public Guid ReportId { get; set; }
    public string Domain { get; set; } = string.Empty;
    public string CorrelationId { get; set; } = string.Empty;
    public DateTime OccurredAt { get; set; }
    public DateTime? PublishedAt { get; set; }
    public DateTime? NextAttemptAt { get; set; }
    public int Attempts { get; set; }
}
