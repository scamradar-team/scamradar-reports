using Grpc.Core;
using ScamRadar.Reports.Api.Models;

namespace ScamRadar.Reports.Tests;

public sealed class ReportWorkflowReviewTests
{
    [Theory]
    [InlineData(ReportReviewStatus.Validated, 1)]
    [InlineData(ReportReviewStatus.Discarded, 0)]
    public async Task RepeatedReviewPreservesHistoryVersionAndEvent(ReportReviewStatus decision, int events)
    {
        await using var fixture = new WorkflowFixture();
        var report = await fixture.Workflow.CreateAsync("example.test", "Relato", "", TestCalls.Create("USER"));
        var first = await fixture.Workflow.ReviewAsync(report.Id.ToString(), decision, "Motivo", 1, TestCalls.Create());
        var reviewedAt = first.ReviewedAt;
        var second = await fixture.Workflow.ReviewAsync(report.Id.ToString(), decision, "Motivo", 1, TestCalls.Create());
        Assert.Equal(reviewedAt, second.ReviewedAt);
        Assert.Equal(2, second.Version);
        Assert.Single(fixture.Database.ReportReviews);
        Assert.Equal(events, fixture.Publisher.PublishedEvents.Count);
        Assert.Equal(events, fixture.Database.ReportOutbox.Count());
        Assert.Equal(Guid.Parse(TestCalls.Owner), second.Reviews.Single().ReviewerId);
        Assert.Empty(await fixture.Workflow.PendingAsync(0, 0, TestCalls.Create()));
        var changed = await Assert.ThrowsAsync<RpcException>(() => fixture.Workflow.ReviewAsync(
            report.Id.ToString(), decision, "Otro motivo", 1, TestCalls.Create()));
        Assert.Equal(StatusCode.Aborted, changed.StatusCode);
    }

    [Fact]
    public async Task OrdinaryUserCannotReviewEvenWithValidInternalToken()
    {
        await using var fixture = new WorkflowFixture();
        var report = await fixture.Workflow.CreateAsync("example.test", "Relato", "", TestCalls.Create("USER"));
        var failure = await Assert.ThrowsAsync<RpcException>(() => fixture.Workflow.ReviewAsync(
            report.Id.ToString(), ReportReviewStatus.Validated, "Motivo", 1, TestCalls.Create("USER")));
        Assert.Equal(StatusCode.PermissionDenied, failure.StatusCode);
        Assert.Equal(ReportReviewStatus.Pending, report.Status);
        Assert.Empty(fixture.Database.ReportReviews);
        Assert.Empty(fixture.Publisher.PublishedEvents);
    }

    [Theory]
    [InlineData(ReportReviewStatus.Pending, "Motivo", 1, StatusCode.InvalidArgument)]
    [InlineData(ReportReviewStatus.Validated, " ", 1, StatusCode.InvalidArgument)]
    [InlineData(ReportReviewStatus.Validated, "Motivo", 0, StatusCode.InvalidArgument)]
    [InlineData(ReportReviewStatus.Validated, "Motivo", 2, StatusCode.Aborted)]
    public async Task InvalidOrStaleReviewHasNoEffects(ReportReviewStatus decision, string reason, int version, StatusCode status)
    {
        await using var fixture = new WorkflowFixture();
        var report = await fixture.Workflow.CreateAsync("example.test", "Relato", "", TestCalls.Create("USER"));
        var failure = await Assert.ThrowsAsync<RpcException>(() => fixture.Workflow.ReviewAsync(
            report.Id.ToString(), decision, reason, version, TestCalls.Create()));
        Assert.Equal(status, failure.StatusCode);
        Assert.Equal(1, report.Version);
        Assert.Empty(fixture.Database.ReportReviews);
    }
}
