using Grpc.Core;
using Grpc.Core.Testing;
using Microsoft.EntityFrameworkCore;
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

    private static ReportsService CreateService(ReportsDbContext database) =>
        new(database, new DomainNormalizer(), new ReportRequestValidator());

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
