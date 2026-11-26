using Grpc.Core;
using Microsoft.Extensions.Options;
using ScamRadar.Reports.Api.Security;

namespace ScamRadar.Reports.Tests;

public sealed class ReportsIdentityTests
{
    [Theory]
    [InlineData("USER", false)]
    [InlineData("ADMIN", true)]
    public void ValidIdentityComesFromAuthenticatedMetadata(string role, bool admin)
    {
        var identity = TestCalls.Security.Require(TestCalls.Create(role), admin);
        Assert.Equal(Guid.Parse(TestCalls.Owner), identity.SubjectId);
        Assert.Equal(role, identity.Role);
    }

    [Fact]
    public void OrdinaryUserCannotModerate()
    {
        var failure = Assert.Throws<RpcException>(() => TestCalls.Security.Require(TestCalls.Create("USER"), true));
        Assert.Equal(StatusCode.PermissionDenied, failure.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("otro-token")]
    public void MissingOrInvalidInternalTokenIsRejected(string token)
    {
        var headers = new Metadata { { "x-internal-token", token } };
        var failure = Assert.Throws<RpcException>(() => TestCalls.Security.Require(TestCalls.Create(headers: headers)));
        Assert.Equal(StatusCode.Unauthenticated, failure.StatusCode);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("{\"subjectId\":\"no-es-uuid\"}")]
    public void MalformedIdentityIsRejected(string value)
    {
        var headers = new Metadata { { "x-internal-token", TestCalls.Token }, { "x-scamradar-identity", value } };
        var failure = Assert.Throws<RpcException>(() => TestCalls.Security.Require(TestCalls.Create(headers: headers)));
        Assert.Equal(StatusCode.Unauthenticated, failure.StatusCode);
    }

    [Fact]
    public void UnconfiguredPrivateAccessFailsClosed()
    {
        var security = new ReportsIdentity(Options.Create(new ReportsSecurityOptions()));
        var failure = Assert.Throws<RpcException>(() => security.Require(TestCalls.Create()));
        Assert.Equal(StatusCode.Unavailable, failure.StatusCode);
    }

    [Fact]
    public void DuplicateMetadataCannotChooseAnIdentity()
    {
        var headers = TestCalls.Create().RequestHeaders;
        headers.Add("x-internal-token", TestCalls.Token);
        Assert.Equal(StatusCode.Unauthenticated,
            Assert.Throws<RpcException>(() => TestCalls.Security.Require(TestCalls.Create(headers: headers))).StatusCode);
    }
}
