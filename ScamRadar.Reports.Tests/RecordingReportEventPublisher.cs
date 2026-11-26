using ScamRadar.Reports.Api.Models;
using ScamRadar.Reports.Api.Services;

namespace ScamRadar.Reports.Tests;

internal sealed class RecordingReportEventPublisher : IReportEventPublisher
{
    public List<ReportChangedEvent> PublishedEvents { get; } = [];
    public List<ReportChangedEvent> Attempts { get; } = [];
    public Exception? Failure { get; set; }

    public Task PublishAsync(ReportChangedEvent reportEvent, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Attempts.Add(reportEvent);
        if (Failure is not null)
        {
            throw Failure;
        }

        PublishedEvents.Add(reportEvent);
        return Task.CompletedTask;
    }
}
