using System.Text.Json;
using Microsoft.Extensions.Options;
using ScamRadar.Reports.Api.Models;
using ScamRadar.Reports.Api.Services;

namespace ScamRadar.Reports.Tests;

public sealed class ReportEventPublisherTests
{
    [Fact]
    public async Task PublisherRetriesTimeoutWithSameEventPayloadAndTimeout()
    {
        var transport = new FakeTransport(new TimeoutException(), null);
        var publisher = CreatePublisher(transport, maxAttempts: 2);
        var message = CreateEvent();

        await publisher.PublishAsync(message, CancellationToken.None);

        Assert.Equal(2, transport.Payloads.Count);
        Assert.Equal(transport.Payloads[0], transport.Payloads[1]);
        Assert.All(transport.Timeouts, timeout => Assert.Equal(TimeSpan.FromSeconds(2), timeout));
        using var json = JsonDocument.Parse(transport.Payloads[0]);
        Assert.Equal(message.EventId.ToString(), json.RootElement.GetProperty("eventId").GetString());
    }

    [Fact]
    public async Task PublisherPropagatesTransportFailureAfterConfiguredAttempts()
    {
        var failure = new ReportEventTransportException("transport failed");
        var transport = new FakeTransport(failure, failure, failure);
        var publisher = CreatePublisher(transport, maxAttempts: 3);

        await Assert.ThrowsAsync<ReportEventTransportException>(
            () => publisher.PublishAsync(CreateEvent(), CancellationToken.None));

        Assert.Equal(3, transport.Payloads.Count);
    }

    [Fact]
    public async Task PublisherWrapsFinalConfirmationTimeout()
    {
        var transport = new FakeTransport(new TimeoutException(), new TimeoutException());
        var publisher = CreatePublisher(transport, maxAttempts: 2);

        var exception = await Assert.ThrowsAsync<ReportEventTransportException>(
            () => publisher.PublishAsync(CreateEvent(), CancellationToken.None));

        Assert.IsType<TimeoutException>(exception.InnerException);
        Assert.Equal(2, transport.Payloads.Count);
    }

    [Fact]
    public async Task PublisherRejectsUnboundedOrInvalidRetrySettings()
    {
        var transport = new FakeTransport();
        var publisher = CreatePublisher(transport, maxAttempts: 0);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => publisher.PublishAsync(CreateEvent(), CancellationToken.None));

        Assert.Empty(transport.Payloads);
    }

    private static ReportEventPublisher CreatePublisher(FakeTransport transport, int maxAttempts) =>
        new(transport, Options.Create(new ReportEventPublisherOptions
        {
            MaxAttempts = maxAttempts,
            TimeoutSeconds = 2,
            RetryDelayMilliseconds = 0
        }));

    [Fact]
    public async Task ValidatedEnvelopeMatchesTrackingWithoutPrivateData()
    {
        var transport = new FakeTransport();
        var message = CreateEvent() with { CorrelationId = "traza-prueba" };
        await CreatePublisher(transport, 1).PublishAsync(message, CancellationToken.None);
        using var json = JsonDocument.Parse(Assert.Single(transport.Payloads));
        var root = json.RootElement;
        Assert.Equal(6, root.EnumerateObject().Count());
        Assert.Equal("ReportValidated", root.GetProperty("eventType").GetString());
        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("traza-prueba", root.GetProperty("correlationId").GetString());
        Assert.Equal(message.ChangedAt, root.GetProperty("occurredAt").GetDateTime());
        Assert.Equal(message.ReportId.ToString(), root.GetProperty("payload").GetProperty("reportId").GetString());
        Assert.Equal(message.Domain, root.GetProperty("payload").GetProperty("domain").GetString());
        Assert.Equal(2, root.GetProperty("payload").EnumerateObject().Count());
    }

    [Fact]
    public async Task DiscardedReportsDoNotPublishValidationEvents()
    {
        var transport = new FakeTransport();
        await CreatePublisher(transport, 1).PublishAsync(CreateEvent() with { Status = ReportReviewStatus.Discarded },
            CancellationToken.None);
        Assert.Empty(transport.Payloads);
    }

    private static ReportChangedEvent CreateEvent() =>
        new(Guid.NewGuid(), Guid.NewGuid(), "example.com", ReportReviewStatus.Validated,
            DateTime.UtcNow, ["https://evidence.example/report"]);

    private sealed class FakeTransport(params Exception?[] failures) : IConfirmedMessageTransport
    {
        private int _attempt;
        public List<byte[]> Payloads { get; } = [];
        public List<TimeSpan> Timeouts { get; } = [];

        public Task PublishAsync(byte[] payload, TimeSpan timeout, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Payloads.Add(payload);
            Timeouts.Add(timeout);
            if (_attempt < failures.Length && failures[_attempt] is { } failure)
            {
                _attempt++;
                throw failure;
            }

            _attempt++;
            return Task.CompletedTask;
        }
    }
}
