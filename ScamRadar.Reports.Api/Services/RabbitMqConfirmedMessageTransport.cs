using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using Microsoft.Extensions.Options;

namespace ScamRadar.Reports.Api.Services;

public sealed class RabbitMqConfirmedMessageTransport(
    IOptions<ReportEventPublisherOptions> options) : IConfirmedMessageTransport
{
    public Task PublishAsync(byte[] payload, TimeSpan timeout, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.Host) ||
            string.IsNullOrWhiteSpace(settings.Username) ||
            string.IsNullOrWhiteSpace(settings.Password))
        {
            throw new InvalidOperationException("RabbitMQ host and credentials must be configured.");
        }

        try
        {
            using var connection = CreateConnection(settings, timeout);
            using var channel = connection.CreateModel();
            channel.ExchangeDeclare(settings.Exchange, ExchangeType.Topic, durable: true);
            channel.ConfirmSelect();

            var properties = channel.CreateBasicProperties();
            properties.Persistent = true;
            properties.ContentType = "application/json";
            using var document = System.Text.Json.JsonDocument.Parse(payload);
            properties.MessageId = document.RootElement.GetProperty("eventId").GetString();
            properties.CorrelationId = document.RootElement.GetProperty("correlationId").GetString();
            var returned = false;
            channel.BasicReturn += (_, _) => returned = true;
            channel.BasicPublish(settings.Exchange, settings.RoutingKey, mandatory: true, properties, payload);
            if (!channel.WaitForConfirms(timeout) || returned)
            {
                throw new ReportEventTransportException("RabbitMQ did not confirm the report event.");
            }
        }
        catch (ReportEventTransportException)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is BrokerUnreachableException or AlreadyClosedException or TimeoutException or IOException)
        {
            throw new ReportEventTransportException("RabbitMQ report-event transport failed.", exception);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    private static IConnection CreateConnection(ReportEventPublisherOptions settings, TimeSpan timeout)
    {
        var factory = new ConnectionFactory
        {
            HostName = settings.Host,
            Port = settings.Port,
            UserName = settings.Username,
            Password = settings.Password,
            RequestedConnectionTimeout = timeout,
            SocketReadTimeout = timeout,
            SocketWriteTimeout = timeout
        };
        return factory.CreateConnection();
    }
}
