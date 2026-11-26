using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using ScamRadar.Reports.Api.Data;
using ScamRadar.Reports.Api.Models;
using ScamRadar.Reports.Api.Validators;

namespace ScamRadar.Reports.Api.Services;

public sealed partial class ReportsService : Reports.ReportsBase
{
    private readonly ScamRadar.Reports.Api.Security.ReportsIdentity _identity;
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
        ILogger<ReportsService> logger,
        ScamRadar.Reports.Api.Security.ReportsIdentity identity)
    {
        _dbContext = dbContext;
        _identity = identity;
        _normalizer = normalizer;
        _validator = validator;
        _eventPublisher = eventPublisher;
        _logger = logger;
    }

    public override async Task<ReviewAdministrativeResponse> ReviewAdministrative(ReviewAdministrativeRequest request, ServerCallContext context)
    {
        var workflow = new ReportWorkflow(_dbContext, _identity, _normalizer,
            new ReportOutboxDispatcher(_dbContext, _eventPublisher,
                Microsoft.Extensions.Logging.Abstractions.NullLogger<ReportOutboxDispatcher>.Instance));
        var report = await ExecuteDatabaseCall(() => workflow.ReviewAsync(request.ReportId,
            (ReportReviewStatus)request.Status, request.Comment, 0, context, legacy: true));
        return new ReviewAdministrativeResponse
        {
            Success = true, ReportId = report.Id.ToString(), Status = (ReviewStatus)report.Status,
            UpdatedAt = report.ReviewedAt!.Value.ToString("O")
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
