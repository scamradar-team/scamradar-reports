using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using ScamRadar.Reports.Api.Data;
using ScamRadar.Reports.Api.Services;
using ScamRadar.Reports.Api.Validators;

namespace ScamRadar.Reports.Tests;

internal sealed class WorkflowFixture : IAsyncDisposable
{
    public ReportsDbContext Database { get; } = new(new DbContextOptionsBuilder<ReportsDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    public RecordingReportEventPublisher Publisher { get; } = new();
    public ReportOutboxDispatcher Dispatcher { get; }
    public ReportWorkflow Workflow { get; }
    public ReportWorkflowService Service { get; }
    public WorkflowFixture()
    {
        Dispatcher = new(Database, Publisher, NullLogger<ReportOutboxDispatcher>.Instance);
        Workflow = new(Database, TestCalls.Security, new DomainNormalizer(), Dispatcher);
        Service = new(Workflow, NullLogger<ReportWorkflowService>.Instance);
    }
    public ValueTask DisposeAsync() => Database.DisposeAsync();
}
