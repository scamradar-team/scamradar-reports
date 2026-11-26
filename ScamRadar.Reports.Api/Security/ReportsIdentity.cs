using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Grpc.Core;
using Microsoft.Extensions.Options;

namespace ScamRadar.Reports.Api.Security;

public sealed class ReportsSecurityOptions
{
    public string InternalToken { get; set; } = string.Empty;
}

public sealed record CallerIdentity(Guid SubjectId, string Role, string CorrelationId);

public sealed class ReportsIdentity(IOptions<ReportsSecurityOptions> options)
{
    public CallerIdentity Require(ServerCallContext context, bool administrator = false)
    {
        var expected = options.Value.InternalToken;
        if (expected.Length < 24) throw Error(StatusCode.Unavailable, "La autenticación interna no está configurada.");
        var token = Header(context, "x-internal-token");
        if (token is null || token.Length > 1024 || !CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(expected)), SHA256.HashData(Encoding.UTF8.GetBytes(token))))
            throw Error(StatusCode.Unauthenticated, "La autenticación interna es obligatoria.");
        CallerIdentity identity;
        try
        {
            var value = Header(context, "x-scamradar-identity");
            if (value is null || value.Length > 2048) throw new FormatException();
            using var document = JsonDocument.Parse(value);
            var root = document.RootElement;
            var subject = root.GetProperty("subjectId").GetGuid();
            var role = root.GetProperty("role").GetString();
            var correlation = root.GetProperty("correlationId").GetString();
            if (subject == Guid.Empty || role is not ("USER" or "ADMIN") ||
                string.IsNullOrWhiteSpace(correlation) || correlation.Length > 128 ||
                root.GetProperty("authVersion").GetInt32() != 1) throw new FormatException();
            var headerCorrelation = Header(context, "x-correlation-id");
            if (headerCorrelation is not null && headerCorrelation != correlation) throw new FormatException();
            identity = new(subject, role, correlation);
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or FormatException or InvalidOperationException)
        {
            throw Error(StatusCode.Unauthenticated, "La identidad interna no es válida.");
        }
        if (administrator && identity.Role != "ADMIN")
            throw Error(StatusCode.PermissionDenied, "La operación requiere un administrador.");
        return identity;
    }

    private static string? Header(ServerCallContext context, string name)
    {
        var entries = context.RequestHeaders.Where(item => item.Key == name).ToArray();
        if (entries.Length > 1) throw Error(StatusCode.Unauthenticated, "La metadata interna está duplicada.");
        return entries.Length == 1 ? entries[0].Value : null;
    }

    private static RpcException Error(StatusCode code, string message) => new(new Status(code, message));
}
