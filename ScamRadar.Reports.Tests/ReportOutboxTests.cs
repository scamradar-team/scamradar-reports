using Grpc.Core;
using ScamRadar.Reports.Api.Models;
using ScamRadar.Reports.Api.Services;

namespace ScamRadar.Reports.Tests;

public sealed class ReportOutboxTests
{
    [Fact]
    public async Task FailedPublicationRemainsRecoverableWithoutDuplicatingTheReview()
    {
        await using var fixture = new WorkflowFixture();
        var report = await fixture.Workflow.CreateAsync("example.test", "Relato", "", TestCalls.Create("USER"));
        fixture.Publisher.Failure = new ReportEventTransportException("Fallo simulado");
        var failure = await Assert.ThrowsAsync<RpcException>(() => fixture.Workflow.ReviewAsync(
            report.Id.ToString(), ReportReviewStatus.Validated, "Motivo", 1, TestCalls.Create()));
        Assert.Equal(StatusCode.Unavailable, failure.StatusCode);
        var message = fixture.Database.ReportOutbox.Single();
        Assert.Null(message.PublishedAt);
        Assert.Equal(1, message.Attempts);
        Assert.False(await fixture.Dispatcher.DeliverAsync(report.Id, CancellationToken.None));
        fixture.Publisher.Failure = null;
        message.NextAttemptAt = DateTime.UtcNow.AddSeconds(-1);
        await fixture.Workflow.ReviewAsync(report.Id.ToString(), ReportReviewStatus.Validated, "Motivo", 1, TestCalls.Create());
        Assert.Single(fixture.Database.ReportReviews);
        Assert.Single(fixture.Publisher.PublishedEvents);
        Assert.NotNull(message.PublishedAt);
        Assert.Equal(2, fixture.Publisher.Attempts.Count);
        Assert.All(fixture.Publisher.Attempts, item => Assert.Equal(message.EventId, item.EventId));
    }

    [Fact]
    public async Task RetryLimitRetainsFailedEventWithoutPublishingAgain()
    {
        await using var fixture = new WorkflowFixture();
        var report = await fixture.Workflow.CreateAsync("example.test", "Relato", "", TestCalls.Create("USER"));
        fixture.Database.ReportOutbox.Add(new ReportOutboxEvent
        {
            EventId = Guid.NewGuid(), ReportId = report.Id, Domain = report.Domain,
            CorrelationId = "prueba", OccurredAt = DateTime.UtcNow, Attempts = ReportOutboxDispatcher.MaximumAttempts
        });
        await fixture.Database.SaveChangesAsync();
        Assert.False(await fixture.Dispatcher.DeliverAsync(report.Id, CancellationToken.None));
        Assert.Single(fixture.Database.ReportOutbox);
        Assert.Empty(fixture.Publisher.Attempts);
    }
}
