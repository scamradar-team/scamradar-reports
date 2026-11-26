using Grpc.Core;
using Grpc.Core.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using ScamRadar.Reports.Api;
using ScamRadar.Reports.Api.Data;
using ScamRadar.Reports.Api.Models;
using ScamRadar.Reports.Api.Services;
using ScamRadar.Reports.Api.Validators;

namespace ScamRadar.Reports.Tests;

public sealed partial class ReportsServiceTests
{
    [Fact]
    public async Task LegacyReviewUsesAuthenticatedAdministratorAndPreservesIdenticalResult()
    {
        await using var database = CreateDatabase();
        var report = CreateReport("example.test");
        database.Reports.Add(report);
        await database.SaveChangesAsync();
        var publisher = new RecordingReportEventPublisher();
        var service = CreateService(database, publisher);
        var request = new ReviewAdministrativeRequest
        {
            ReportId = report.Id.ToString(), Status = ReviewStatus.Validated,
            Comment = "Motivo", Reviewer = TestCalls.Other
        };
        var denied = await Assert.ThrowsAsync<RpcException>(() => service.ReviewAdministrative(request, TestCalls.Create("USER")));
        Assert.Equal(StatusCode.PermissionDenied, denied.StatusCode);
        var first = await service.ReviewAdministrative(request, TestCalls.Create());
        var replay = await service.ReviewAdministrative(request, TestCalls.Create());
        Assert.Equal(first, replay);
        Assert.Single(publisher.PublishedEvents);
        Assert.Equal(Guid.Parse(TestCalls.Owner), database.ReportReviews.Single().ReviewerId);
    }

    [Fact]
    public async Task ReviewAdministrativePersistsDecisionReasonAndTimestamp()
    {
        await using var database = CreateDatabase();
        var report = CreateReport("example.com");
        database.Reports.Add(report);
        await database.SaveChangesAsync();
        var service = CreateService(database);

        var response = await service.ReviewAdministrative(new ReviewAdministrativeRequest
        {
            ReportId = report.Id.ToString(),
            Status = ReviewStatus.Discarded,
            Comment = "Evidence could not be verified."
        }, CreateCallContext());
        var savedReport = await database.Reports.SingleAsync();

        Assert.True(response.Success);
        Assert.Equal(ReportReviewStatus.Discarded, savedReport.Status);
        Assert.Equal("Evidence could not be verified.", savedReport.ReviewReason);
        Assert.NotNull(savedReport.ReviewedAt);
        Assert.Equal(DateTime.Parse(response.UpdatedAt).ToUniversalTime(), savedReport.ReviewedAt);
    }

    [Fact]
    public async Task ReviewAdministrativePublishesReportChangeEvent()
    {
        await using var database = CreateDatabase();
        var report = CreateReport("example.com");
        report.EvidenceReferences = ["https://evidence.example/report"];
        database.Reports.Add(report);
        await database.SaveChangesAsync();
        var publisher = new RecordingReportEventPublisher();
        var service = CreateService(database, publisher);

        await service.ReviewAdministrative(new ReviewAdministrativeRequest
        {
            ReportId = report.Id.ToString(),
            Status = ReviewStatus.Validated,
            Comment = "Verified"
        }, CreateCallContext());

        var published = Assert.Single(publisher.PublishedEvents);
        Assert.Equal(report.Id, published.ReportId);
        Assert.Equal(ReportReviewStatus.Validated, published.Status);
        Assert.NotEqual(Guid.Empty, published.EventId);
    }

    [Fact]
    public async Task ReviewAdministrativeReturnsUnavailableWhenEventDeliveryFails()
    {
        await using var database = CreateDatabase();
        var report = CreateReport("example.com");
        database.Reports.Add(report);
        await database.SaveChangesAsync();
        var publisher = new RecordingReportEventPublisher
        {
            Failure = new ReportEventTransportException("transport failed")
        };
        var service = CreateService(database, publisher);

        var exception = await Assert.ThrowsAsync<RpcException>(() => service.ReviewAdministrative(
            new ReviewAdministrativeRequest
            {
                ReportId = report.Id.ToString(),
                Status = ReviewStatus.Validated,
                Comment = "Verified"
            }, CreateCallContext()));

        Assert.Equal(StatusCode.Unavailable, exception.StatusCode);
        Assert.Equal(ReportReviewStatus.Validated, (await database.Reports.SingleAsync()).Status);
    }

    [Fact]
    public async Task ReviewAdministrativeRejectsPendingAsDecision()
    {
        await using var database = CreateDatabase();
        var service = CreateService(database);

        var exception = await Assert.ThrowsAsync<RpcException>(() => service.ReviewAdministrative(
            new ReviewAdministrativeRequest { ReportId = Guid.NewGuid().ToString(), Status = ReviewStatus.Pending },
            CreateCallContext()));

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
    }

}
