namespace ScamRadar.Reports.Api.Models;

public sealed class ReportReview
{
    public Guid Id { get; set; }
    public Guid ReportId { get; set; }
    public Guid? ReviewerId { get; set; }
    public ReportReviewStatus Decision { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime ReviewedAt { get; set; }
    public int PreviousVersion { get; set; }
}
