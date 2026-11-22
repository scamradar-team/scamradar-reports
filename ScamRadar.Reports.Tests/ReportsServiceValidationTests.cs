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

public sealed class ReportsServiceValidationTests
{
    [Fact]
    public async Task NormalizeDomainReturnsCanonicalDomain()
    {
        await using var database = CreateDatabase();
        var service = CreateService(database);

        var response = await service.NormalizeDomain(
            new NormalizeDomainRequest { Domain = "Example.COM." },
            CreateCallContext());

        Assert.Equal("example.com", response.NormalizedDomain);
        Assert.True(response.IsValid);
    }

    [Fact]
    public async Task NormalizeDomainRejectsInvalidDomain()
    {
        await using var database = CreateDatabase();
        var service = CreateService(database);

        var exception = await Assert.ThrowsAsync<RpcException>(() => service.NormalizeDomain(
            new NormalizeDomainRequest { Domain = "invalid_@@.com" },
            CreateCallContext()));

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
    }

    [Fact]
    public async Task GetReportDetailReturnsNotFoundForUnknownReport()
    {
        await using var database = CreateDatabase();
        var service = CreateService(database);

        var exception = await Assert.ThrowsAsync<RpcException>(() => service.GetReportDetail(
            new ReportDetailRequest { ReportId = Guid.NewGuid().ToString(), Domain = "example.com" },
            CreateCallContext()));

        Assert.Equal(StatusCode.NotFound, exception.StatusCode);
    }

    [Fact]
    public async Task ListReportHistoryRejectsInvalidPageSize()
    {
        await using var database = CreateDatabase();
        var service = CreateService(database);

        var exception = await Assert.ThrowsAsync<RpcException>(() => service.ListReportHistory(
            new ReportHistoryRequest { Domain = "example.com", PageSize = 101 },
            CreateCallContext()));

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
    }

    [Fact]
    public async Task ListReportHistoryReturnsGrpcInternalWhenDatabaseFails()
    {
        var database = CreateDatabase();
        var service = CreateService(database);
        await database.DisposeAsync();

        var exception = await Assert.ThrowsAsync<RpcException>(() => service.ListReportHistory(
            new ReportHistoryRequest { Domain = "example.com" }, CreateCallContext()));

        Assert.Equal(StatusCode.Internal, exception.StatusCode);
    }

    [Fact]
    public async Task ReviewAdministrativeReturnsNotFoundForUnknownReport()
    {
        await using var database = CreateDatabase();
        var service = CreateService(database);

        var exception = await Assert.ThrowsAsync<RpcException>(() => service.ReviewAdministrative(
            new ReviewAdministrativeRequest
            {
                ReportId = Guid.NewGuid().ToString(),
                Status = ReviewStatus.Validated,
                Comment = "Verified"
            },
            CreateCallContext()));

        Assert.Equal(StatusCode.NotFound, exception.StatusCode);
    }

    private static ReportsDbContext CreateDatabase() =>
        new(new DbContextOptionsBuilder<ReportsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static ReportsService CreateService(ReportsDbContext database) =>
        new(database, new DomainNormalizer(), new ReportRequestValidator(),
            new RecordingReportEventPublisher(), NullLogger<ReportsService>.Instance);

    private static ServerCallContext CreateCallContext() => TestServerCallContext.Create(
        "test", "localhost", DateTime.UtcNow.AddMinutes(1), new Metadata(), CancellationToken.None,
        "ipv4:127.0.0.1:8080", null, null, _ => Task.CompletedTask, () => new WriteOptions(), _ => { });
}
