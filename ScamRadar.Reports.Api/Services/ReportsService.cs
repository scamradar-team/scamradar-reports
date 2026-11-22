using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using ScamRadar.Reports.Api.Data;
using ScamRadar.Reports.Api.Models;
using ScamRadar.Reports.Api.Validators;

namespace ScamRadar.Reports.Api.Services;

public sealed class ReportsService : Reports.ReportsBase
{
    private const int DefaultPageSize = 20;
    private const int MaximumPageSize = 100;
    private readonly ReportsDbContext _dbContext;
    private readonly DomainNormalizer _normalizer;
    private readonly ReportRequestValidator _validator;
    private readonly IReportEventPublisher _eventPublisher;
    private readonly ILogger<ReportsService> _logger;

    public ReportsService(
        ReportsDbContext dbContext,
        DomainNormalizer normalizer,
        ReportRequestValidator validator,
        IReportEventPublisher eventPublisher,
        ILogger<ReportsService> logger)
    {
        _dbContext = dbContext;
        _normalizer = normalizer;
        _validator = validator;
        _eventPublisher = eventPublisher;
        _logger = logger;
    }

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
    public override async Task<ReviewAdministrativeResponse> ReviewAdministrative(ReviewAdministrativeRequest request, ServerCallContext context)
    {
        var status = (ReportReviewStatus)request.Status;
        try
        {
            _validator.ValidateAdministrativeStatus(status);
        }
        catch (ArgumentOutOfRangeException)
        {
            throw InvalidArgument("The requested review status is not allowed.");
        }

        if (!Guid.TryParse(request.ReportId, out var reportId) ||
            string.IsNullOrWhiteSpace(request.Comment) ||
            request.Comment.Length > 2000)
        {
            throw InvalidArgument("A valid report ID and review reason are required.");
        }

        var report = await ExecuteDatabaseCall(() => _dbContext.Reports.SingleOrDefaultAsync(
            item => item.Id == reportId && item.Status == ReportReviewStatus.Pending, context.CancellationToken));
        if (report is null)
        {
            throw NotFound();
        }

        var reviewedAt = DateTime.UtcNow;
        report.Status = status;
        report.ReviewReason = request.Comment.Trim();
        report.ReviewedAt = reviewedAt;
        await ExecuteDatabaseCall(async () =>
        {
            await _dbContext.SaveChangesAsync(context.CancellationToken);
            return true;
        });

        try
        {
            await _eventPublisher.PublishAsync(new ReportChangedEvent(
                Guid.NewGuid(), report.Id, report.Domain, report.Status, reviewedAt, report.EvidenceReferences),
                context.CancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "The report event could not be delivered after retries.");
            throw new RpcException(new Status(StatusCode.Unavailable, "The report event could not be delivered."));
        }

        return new ReviewAdministrativeResponse
        {
            Success = true,
            ReportId = report.Id.ToString(),
            Status = request.Status,
            UpdatedAt = reviewedAt.ToString("O")
        };
    }
    private string NormalizeAndValidate(string value)
    {
        try
        {
            _validator.ValidateDomain(value);
        }
        catch (ArgumentException)
        {
            throw InvalidArgument("A domain is required.");
        }

        var domain = _normalizer.NormalizeDomain(value);
        if (!_normalizer.IsDomainValid(domain))
        {
            throw InvalidArgument("The domain is invalid.");
        }

        return domain;
    }
    private static ReportDetail ToDetail(Report report) => new()
    {
        ReportId = report.Id.ToString(),
        NormalizedDomain = report.Domain,
        Title = report.DeclaredSeller,
        Description = report.OriginalUrl,
        CreatedAt = report.CreatedAt.ToString("O"),
        ReviewStatus = (ReviewStatus)report.Status,
        HasHistory = true,
        EvidenceReferences = { report.EvidenceReferences }
    };

    private async Task<T> ExecuteDatabaseCall<T>(Func<Task<T>> operation)
    {
        try
        {
            return await operation();
        }
        catch (RpcException)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "A database operation failed while processing a report request.");
            throw new RpcException(new Status(StatusCode.Internal, "An internal error occurred while accessing reports."));
        }
    }

    private static RpcException InvalidArgument(string message) =>
        new(new Status(StatusCode.InvalidArgument, message));

    private static RpcException NotFound() =>
        new(new Status(StatusCode.NotFound, "Report was not found or is no longer pending."));
}
