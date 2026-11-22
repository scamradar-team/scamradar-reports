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

public sealed class ReportsServiceTests
{
    [Fact]
    public async Task GetReportDetailFindsReportByNormalizedDomainAndId()
    {
        await using var database = CreateDatabase();
        var report = CreateReport("example.com");
        report.EvidenceReferences = ["https://evidence.example/detail"];
        database.Reports.Add(report);
        await database.SaveChangesAsync();
        var service = CreateService(database);

        var result = await service.GetReportDetail(new ReportDetailRequest
        {
            ReportId = report.Id.ToString(),
            Domain = "Example.COM."
        }, CreateCallContext());

        Assert.Equal(report.Id.ToString(), result.ReportId);
        Assert.Equal("example.com", result.NormalizedDomain);
        Assert.Equal(ReviewStatus.Pending, result.ReviewStatus);
        Assert.Equal("https://evidence.example/detail", result.EvidenceReferences.Single());
    }

    [Fact]
    public async Task ListReportHistoryFiltersAndPaginatesByDomain()
    {
        await using var database = CreateDatabase();
        database.Reports.AddRange(CreateReport("example.com"), CreateReport("example.com"), CreateReport("other.com"));
        await database.SaveChangesAsync();
        var service = CreateService(database);

        var firstPage = await service.ListReportHistory(new ReportHistoryRequest
        {
            Domain = "EXAMPLE.com",
            PageSize = 1
        }, CreateCallContext());
        var secondPage = await service.ListReportHistory(new ReportHistoryRequest
        {
            Domain = "example.com",
            PageSize = 1,
            PageToken = int.Parse(firstPage.NextPageToken)
        }, CreateCallContext());

        Assert.Equal(2, firstPage.TotalCount);
        Assert.Single(firstPage.Items);
        Assert.Equal("1", firstPage.NextPageToken);
        Assert.Single(secondPage.Items);
        Assert.Empty(secondPage.NextPageToken);
    }

    [Fact]
    public async Task ListReportHistorySeparatesActiveStatusesAndEvidenceReferences()
    {
        await using var database = CreateDatabase();
        var pending = CreateReport("example.com");
        pending.EvidenceReferences = ["https://evidence.example/pending"];
        var validated = CreateReport("example.com");
        validated.Status = ReportReviewStatus.Validated;
        validated.EvidenceReferences = ["https://evidence.example/validated"];
        var discarded = CreateReport("example.com");
        discarded.Status = ReportReviewStatus.Discarded;
        database.Reports.AddRange(pending, validated, discarded);
        await database.SaveChangesAsync();

        var response = await CreateService(database).ListReportHistory(
            new ReportHistoryRequest { Domain = "example.com" }, CreateCallContext());

        Assert.Equal(2, response.TotalCount);
        Assert.Equal(1, response.PendingCount);
        Assert.Equal(1, response.ValidatedCount);
        Assert.Single(response.PendingItems);
        Assert.Single(response.ValidatedItems);
        Assert.Equal("https://evidence.example/pending", response.PendingItems[0].EvidenceReferences.Single());
        Assert.Equal("https://evidence.example/validated", response.ValidatedItems[0].EvidenceReferences.Single());
        Assert.DoesNotContain(response.Items, item => item.ReviewStatus == ReviewStatus.Discarded);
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
        Assert.Equal(report.EvidenceReferences, published.EvidenceReferences);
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

    private static ReportsDbContext CreateDatabase() =>
        new(new DbContextOptionsBuilder<ReportsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static ReportsService CreateService(
        ReportsDbContext database,
        IReportEventPublisher? publisher = null) =>
        new(database, new DomainNormalizer(), new ReportRequestValidator(),
            publisher ?? new RecordingReportEventPublisher(), NullLogger<ReportsService>.Instance);

    private static Report CreateReport(string domain) => new()
    {
        Id = Guid.NewGuid(),
        Domain = domain,
        OriginalUrl = $"https://{domain}/offer",
        DeclaredSeller = "Example seller",
        CreatedAt = DateTime.UtcNow
    };

    private static ServerCallContext CreateCallContext() => TestServerCallContext.Create(
        method: "test",
        host: "localhost",
        deadline: DateTime.UtcNow.AddMinutes(1),
        requestHeaders: new Metadata(),
        cancellationToken: CancellationToken.None,
        peer: "ipv4:127.0.0.1:8080",
        authContext: null,
        contextPropagationToken: null,
        writeHeadersFunc: _ => Task.CompletedTask,
        writeOptionsGetter: () => new WriteOptions(),
        writeOptionsSetter: _ => { });
}
