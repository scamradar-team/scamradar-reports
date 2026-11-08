using Grpc.Core;
using ScamRadar.Reports.Api.Models;
using ScamRadar.Reports.Api.Validators;

namespace ScamRadar.Reports.Api.Services;

public sealed class ReportsService : Reports.ReportsBase
{
    private readonly DomainNormalizer _normalizer;
    private readonly ReportRequestValidator _validator;

    public ReportsService(DomainNormalizer normalizer, ReportRequestValidator validator)
    {
        _normalizer = normalizer;
        _validator = validator;
    }

    public override Task<NormalizeDomainResponse> NormalizeDomain(NormalizeDomainRequest request, ServerCallContext context)
    {
        _validator.ValidateDomain(request.Domain);

        var normalized = _normalizer.NormalizeDomain(request.Domain);
        return Task.FromResult(new NormalizeDomainResponse
        {
            NormalizedDomain = normalized,
            IsValid = _normalizer.IsDomainValid(normalized)
        });
    }

    public override Task<ReportDetail> GetReportDetail(ReportDetailRequest request, ServerCallContext context)
    {
        _validator.ValidateDomain(request.Domain);

        var normalized = _normalizer.NormalizeDomain(request.Domain);
        return Task.FromResult(new ReportDetail
        {
            ReportId = request.ReportId,
            NormalizedDomain = normalized,
            Title = "Domain review",
            Description = "Background record associated with the domain.",
            CreatedAt = DateTime.UtcNow.ToString("O"),
            ReviewStatus = ReviewStatus.Pending,
            HasHistory = true
        });
    }

    public override Task<ReportHistoryResponse> ListReportHistory(ReportHistoryRequest request, ServerCallContext context)
    {
        _validator.ValidateDomain(request.Domain);

        var normalized = _normalizer.NormalizeDomain(request.Domain);
        var item = new ReportDetail
        {
            ReportId = "report-001",
            NormalizedDomain = normalized,
            Title = "Recent report",
            Description = "Historical investigation result.",
            CreatedAt = DateTime.UtcNow.ToString("O"),
            ReviewStatus = ReviewStatus.Validated,
            HasHistory = true
        };

        return Task.FromResult(new ReportHistoryResponse
        {
            TotalCount = 1,
            NextPageToken = string.Empty,
            Items = { item }
        });
    }

    public override Task<ReviewAdministrativeResponse> ReviewAdministrative(ReviewAdministrativeRequest request, ServerCallContext context)
    {
        _validator.ValidateAdministrativeStatus((ReportReviewStatus)request.Status);

        return Task.FromResult(new ReviewAdministrativeResponse
        {
            Success = true,
            ReportId = request.ReportId,
            Status = request.Status,
            UpdatedAt = DateTime.UtcNow.ToString("O")
        });
    }
}
