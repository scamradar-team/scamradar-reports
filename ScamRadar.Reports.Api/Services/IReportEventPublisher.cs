using ScamRadar.Reports.Api.Models;

namespace ScamRadar.Reports.Api.Services;

public interface IReportEventPublisher
{
    Task PublishAsync(ReportChangedEvent reportEvent, CancellationToken cancellationToken);
}
