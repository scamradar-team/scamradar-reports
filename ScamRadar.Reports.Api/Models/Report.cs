namespace ScamRadar.Reports.Api.Models;

public sealed class Report
{
    public Guid Id { get; set; }
    public Guid? OwnerId { get; set; }
    public string Description { get; set; } = string.Empty;
    public int Version { get; set; } = 1;
    public List<ReportReview> Reviews { get; set; } = [];
    public string Domain { get; set; } = string.Empty;
    public string OriginalUrl { get; set; } = string.Empty;
    public string DeclaredSeller { get; set; } = string.Empty;
    public string[] EvidenceReferences { get; set; } = [];
    public ReportReviewStatus Status { get; set; } = ReportReviewStatus.Pending;
    public string? ReviewReason { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
