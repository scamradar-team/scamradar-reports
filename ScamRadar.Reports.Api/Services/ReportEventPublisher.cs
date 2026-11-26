using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using ScamRadar.Reports.Api.Models;

namespace ScamRadar.Reports.Api.Services;

public sealed class ReportEventPublisher(
    IConfirmedMessageTransport transport,
    IOptions<ReportEventPublisherOptions> options) : IReportEventPublisher
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task PublishAsync(ReportChangedEvent reportEvent, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (settings.MaxAttempts < 1 || settings.TimeoutSeconds < 1 ||
            settings.RetryDelayMilliseconds < 0)
        {
            throw new InvalidOperationException("RabbitMQ retry and timeout settings are invalid.");
        }

        if (reportEvent.Status != ReportReviewStatus.Validated) return;
        var payload = JsonSerializer.SerializeToUtf8Bytes(new
        {
            reportEvent.EventId, EventType = "ReportValidated", SchemaVersion = 1,
            OccurredAt = reportEvent.ChangedAt,
            CorrelationId = reportEvent.CorrelationId ?? reportEvent.EventId.ToString(),
            Payload = new { reportEvent.ReportId, reportEvent.Domain }
        }, JsonOptions);
        for (var attempt = 1; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await transport.PublishAsync(payload, TimeSpan.FromSeconds(settings.TimeoutSeconds), cancellationToken);
                return;
            }
            catch (Exception exception) when (exception is ReportEventTransportException or TimeoutException)
            {
                if (attempt >= settings.MaxAttempts)
                {
                    throw exception is ReportEventTransportException transportException
                        ? transportException
                        : new ReportEventTransportException("RabbitMQ confirmation timed out.", exception);
                }

                await Task.Delay(settings.RetryDelayMilliseconds, cancellationToken);
            }
        }
    }
}
