using Grpc.Core;
using ScamRadar.Reports.Api.Models;
using Contracts = ScamRadar.Reports.Api.Workflow;

namespace ScamRadar.Reports.Api.Services;

public sealed class ReportWorkflowService(ReportWorkflow workflow, ILogger<ReportWorkflowService> logger)
    : Contracts.ReportWorkflow.ReportWorkflowBase
{
    public override Task<Contracts.ReportRecord> CreateReport(Contracts.CreateReportRequest request, ServerCallContext context) =>
        Execute(async () => Map(await workflow.CreateAsync(request.Domain, request.Description, request.DeclaredSeller, context)));

    public override Task<Contracts.ReportRecord> GetReport(Contracts.GetReportRequest request, ServerCallContext context) =>
        Execute(async () => Map(await workflow.GetAsync(request.Id, context)));

    public override Task<Contracts.ReportRecord> ReviewReport(Contracts.ReviewReportRequest request, ServerCallContext context) =>
        Execute(async () => Map(await workflow.ReviewAsync(request.ReportId, (ReportReviewStatus)request.Decision,
            request.Reason, request.ExpectedVersion, context)));

    public override Task<Contracts.PendingReportsResponse> ListPendingReports(
        Contracts.PendingReportsRequest request, ServerCallContext context) => Execute(async () =>
    {
        var size = request.PageSize == 0 ? 20 : request.PageSize;
        var items = await workflow.PendingAsync(request.PageSize, request.PageToken, context);
        var response = new Contracts.PendingReportsResponse
        {
            NextPageToken = items.Count > size ? (request.PageToken + size).ToString() : string.Empty
        };
        response.Items.AddRange(items.Take(size).Select(Map));
        return response;
    });

    private async Task<T> Execute<T>(Func<Task<T>> operation)
    {
        try { return await operation(); }
        catch (RpcException) { throw; }
        catch (OperationCanceledException) { throw; }
        catch (Exception)
        {
            logger.LogError("Falló una operación de reportes.");
            throw new RpcException(new Status(StatusCode.Internal, "No se pudo completar la operación de reportes."));
        }
    }

    private static Contracts.ReportRecord Map(Report report)
    {
        var result = new Contracts.ReportRecord
        {
            Id = report.Id.ToString(), Domain = report.Domain, Description = report.Description,
            DeclaredSeller = report.DeclaredSeller, Status = (ReviewStatus)report.Status,
            Version = report.Version, CreatedAt = report.CreatedAt.ToString("O")
        };
        result.Reviews.AddRange(report.Reviews.OrderBy(item => item.ReviewedAt).Select(item => new Contracts.ReportReviewRecord
        {
            Decision = (ReviewStatus)item.Decision, Reason = item.Reason, ReviewedAt = item.ReviewedAt.ToString("O")
        }));
        return result;
    }
}
