using System.Text.Json;
using Grpc.Core;
using Grpc.Core.Testing;
using Microsoft.Extensions.Options;
using ScamRadar.Reports.Api.Security;

namespace ScamRadar.Reports.Tests;

internal static class TestCalls
{
    public const string Token = "token-interno-exclusivo-de-pruebas";
    public const string Owner = "11111111-1111-4111-8111-111111111111";
    public const string Other = "22222222-2222-4222-8222-222222222222";
    public static ReportsIdentity Security => new(Options.Create(new ReportsSecurityOptions { InternalToken = Token }));
    public static ServerCallContext Create(string role = "ADMIN", string subject = Owner, Metadata? headers = null) =>
        TestServerCallContext.Create("test", "localhost", DateTime.UtcNow.AddMinutes(1), headers ?? new Metadata
        {
            { "x-internal-token", Token },
            { "x-scamradar-identity", JsonSerializer.Serialize(new
                { subjectId = subject, role, correlationId = "correlacion-de-prueba", authVersion = 1 }) }
        }, CancellationToken.None, "ipv4:127.0.0.1:8080", null, null,
        _ => Task.CompletedTask, () => new WriteOptions(), _ => { });
}
