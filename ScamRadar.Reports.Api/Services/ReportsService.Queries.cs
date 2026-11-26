using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using ScamRadar.Reports.Api.Data;
using ScamRadar.Reports.Api.Models;
using ScamRadar.Reports.Api.Validators;

namespace ScamRadar.Reports.Api.Services;

public sealed partial class ReportsService
{
    public override Task<NormalizeDomainResponse> NormalizeDomain(NormalizeDomainRequest request, ServerCallContext context)
    {
        var domain = NormalizeAndValidate(request.Domain);
        return Task.FromResult(new NormalizeDomainResponse
        {
            NormalizedDomain = domain,
            IsValid = true
        });
    }
    public override async Task<ReportDetail> GetReportDetail(ReportDetailRequest request, ServerCallContext context)
    {
        var domain = NormalizeAndValidate(request.Domain);
        if (!Guid.TryParse(request.ReportId, out var reportId))
        {
            throw InvalidArgument("A valid report ID is required.");
        }

        var report = await ExecuteDatabaseCall(() => _dbContext.Reports.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == reportId && item.Domain == domain, context.CancellationToken));
        return report is null ? throw NotFound() : ToDetail(report);
    }
    public override async Task<ReportHistoryResponse> ListReportHistory(ReportHistoryRequest request, ServerCallContext context)
    {
        var domain = NormalizeAndValidate(request.Domain);
        if (request.PageToken < 0 || request.PageSize < 0 || request.PageSize > MaximumPageSize)
        {
            throw InvalidArgument("Page token must be non-negative and page size must be between 0 and 100.");
        }

        var pageSize = request.PageSize <= 0 ? DefaultPageSize : request.PageSize;
        var pendingCount = await ExecuteDatabaseCall(() => _dbContext.Reports.AsNoTracking().CountAsync(
            item => item.Domain == domain && item.Status == ReportReviewStatus.Pending, context.CancellationToken));
        var validatedCount = await ExecuteDatabaseCall(() => _dbContext.Reports.AsNoTracking().CountAsync(
            item => item.Domain == domain && item.Status == ReportReviewStatus.Validated, context.CancellationToken));
        var totalCount = pendingCount + validatedCount;
        var reports = await ExecuteDatabaseCall(() => _dbContext.Reports.AsNoTracking()
            .Where(item => item.Domain == domain &&
                (item.Status == ReportReviewStatus.Pending || item.Status == ReportReviewStatus.Validated))
            .OrderByDescending(item => item.CreatedAt)
            .ThenByDescending(item => item.Id)
            .Skip(request.PageToken)
            .Take(pageSize)
            .ToListAsync(context.CancellationToken));
        var nextOffset = request.PageToken + reports.Count;

        return new ReportHistoryResponse
        {
            TotalCount = totalCount,
            PendingCount = pendingCount,
            ValidatedCount = validatedCount,
            NextPageToken = nextOffset < totalCount ? nextOffset.ToString() : string.Empty,
            Items = { reports.Select(ToDetail) },
            PendingItems = { reports.Where(item => item.Status == ReportReviewStatus.Pending).Select(ToDetail) },
            ValidatedItems = { reports.Where(item => item.Status == ReportReviewStatus.Validated).Select(ToDetail) }
        };
    }
}
