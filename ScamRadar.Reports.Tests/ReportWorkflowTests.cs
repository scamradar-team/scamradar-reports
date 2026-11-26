using Grpc.Core;
using ScamRadar.Reports.Api;
using ScamRadar.Reports.Api.Models;
using Contracts = ScamRadar.Reports.Api.Workflow;

namespace ScamRadar.Reports.Tests;

public sealed class ReportWorkflowTests
{
    [Fact]
    public async Task CreationAssignsOwnerAndPrivateReadsAreIsolated()
    {
        await using var fixture = new WorkflowFixture();
        var report = await fixture.Service.CreateReport(new Contracts.CreateReportRequest
        {
            Domain = " Tienda.Example.TEST. ", Description = "Oferta recibida", DeclaredSeller = "Vendedor declarado"
        }, TestCalls.Create("USER"));
        Assert.Equal("tienda.example.test", report.Domain);
        Assert.Equal(1, report.Version);
        Assert.Equal(ReviewStatus.Pending, report.Status);
        Assert.Empty(report.Reviews);
        var retrieved = await fixture.Service.GetReport(new() { Id = report.Id }, TestCalls.Create("USER"));
        Assert.Equal(report, retrieved);
        var failure = await Assert.ThrowsAsync<RpcException>(() =>
            fixture.Service.GetReport(new() { Id = report.Id }, TestCalls.Create("USER", TestCalls.Other)));
        Assert.Equal(StatusCode.NotFound, failure.StatusCode);
        Assert.Equal(report, await fixture.Service.GetReport(new() { Id = report.Id }, TestCalls.Create()));
    }

    [Theory]
    [InlineData("", "Relato", "")]
    [InlineData("https://example.test", "Relato", "")]
    [InlineData("bad_domain.test", "Relato", "")]
    [InlineData("tienda.a", "Relato", "")]
    [InlineData("tienda.1", "Relato", "")]
    [InlineData("127.0.0.11", "Relato", "")]
    [InlineData("example.test", " ", "")]
    [InlineData("example.test", "Relato", " ")]
    public async Task InvalidCreationDoesNotPersist(string domain, string description, string seller)
    {
        await using var fixture = new WorkflowFixture();
        var failure = await Assert.ThrowsAsync<RpcException>(() => fixture.Service.CreateReport(new()
            { Domain = domain, Description = description, DeclaredSeller = seller }, TestCalls.Create("USER")));
        Assert.Equal(StatusCode.InvalidArgument, failure.StatusCode);
        Assert.Empty(fixture.Database.Reports);
    }

    [Fact]
    public async Task AdminPendingListPaginatesWithoutExposingAnotherUsersReportsToUsers()
    {
        await using var fixture = new WorkflowFixture();
        await fixture.Workflow.CreateAsync("example.test", "Uno", "", TestCalls.Create("USER"));
        await fixture.Workflow.CreateAsync("other.test", "Dos", "", TestCalls.Create("USER"));
        var first = await fixture.Service.ListPendingReports(new() { PageSize = 1 }, TestCalls.Create());
        Assert.Single(first.Items);
        Assert.Equal("1", first.NextPageToken);
        var second = await fixture.Service.ListPendingReports(new() { PageSize = 1, PageToken = 1 }, TestCalls.Create());
        Assert.Single(second.Items);
        Assert.NotEqual(first.Items[0].Id, second.Items[0].Id);
        Assert.Empty(second.NextPageToken);
        Assert.Equal(StatusCode.PermissionDenied, (await Assert.ThrowsAsync<RpcException>(() =>
            fixture.Service.ListPendingReports(new(), TestCalls.Create("USER")))).StatusCode);
        Assert.Equal(StatusCode.InvalidArgument, (await Assert.ThrowsAsync<RpcException>(() =>
            fixture.Service.ListPendingReports(new() { PageSize = 101 }, TestCalls.Create()))).StatusCode);
    }

    [Fact]
    public async Task UnicodeDomainUsesIdnaWithoutVisitingTheSite()
    {
        await using var fixture = new WorkflowFixture();
        var report = await fixture.Workflow.CreateAsync("BÜCHER.example", "Relato", "", TestCalls.Create("USER"));
        Assert.Equal("xn--bcher-kva.example", report.Domain);
    }
}
