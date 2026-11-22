namespace ScamRadar.Reports.Api.Services;

public interface IConfirmedMessageTransport
{
    Task PublishAsync(byte[] payload, TimeSpan timeout, CancellationToken cancellationToken);
}
