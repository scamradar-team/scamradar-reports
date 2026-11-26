using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using ScamRadar.Reports.Api.Data;
using ScamRadar.Reports.Api.Models;
using ScamRadar.Reports.Api.Security;
using ScamRadar.Reports.Api.Validators;

namespace ScamRadar.Reports.Api.Services;

public sealed partial class ReportWorkflow(
    ReportsDbContext database, ReportsIdentity identity, DomainNormalizer normalizer, ReportOutboxDispatcher dispatcher)
{
    public async Task<Report> CreateAsync(string domain, string description, string seller, ServerCallContext context)
    {
        var caller = identity.Require(context);
        if (string.IsNullOrWhiteSpace(domain))
            throw Error(StatusCode.InvalidArgument, "El dominio es obligatorio.");
        domain = normalizer.NormalizeDomain(domain);
        if (!normalizer.IsDomainValid(domain) || string.IsNullOrWhiteSpace(description) || description.Length > 5000 ||
            seller.Length > 200 || (seller.Length > 0 && string.IsNullOrWhiteSpace(seller)))
            throw Error(StatusCode.InvalidArgument, "El dominio, descripción o vendedor no son válidos.");
        var report = new Report
        {
            Id = Guid.NewGuid(), OwnerId = caller.SubjectId, Domain = domain,
            Description = description.Trim(), DeclaredSeller = seller.Trim(), CreatedAt = DatabaseTime()
        };
        database.Reports.Add(report);
        await database.SaveChangesAsync(context.CancellationToken);
        return report;
    }

    public async Task<Report> GetAsync(string id, ServerCallContext context)
    {
        var caller = identity.Require(context);
        var reportId = ParseId(id);
        var report = await database.Reports.AsNoTracking().Include(item => item.Reviews)
            .SingleOrDefaultAsync(item => item.Id == reportId &&
                (item.OwnerId == caller.SubjectId || caller.Role == "ADMIN"), context.CancellationToken);
        return report ?? throw Error(StatusCode.NotFound, "El reporte no está disponible.");
    }

    public async Task<List<Report>> PendingAsync(int size, int offset, ServerCallContext context)
    {
        identity.Require(context, administrator: true);
        if (size is < 0 or > 100 || offset < 0)
            throw Error(StatusCode.InvalidArgument, "La paginación no es válida.");
        return await database.Reports.AsNoTracking().Include(item => item.Reviews)
            .Where(item => item.Status == ReportReviewStatus.Pending)
            .OrderBy(item => item.CreatedAt).ThenBy(item => item.Id)
            .Skip(offset).Take((size == 0 ? 20 : size) + 1).ToListAsync(context.CancellationToken);
    }

    private static DateTime DatabaseTime()
    {
        var now = DateTime.UtcNow;
        return new DateTime(now.Ticks - now.Ticks % 10, DateTimeKind.Utc);
    }

    private static Guid ParseId(string value) => Guid.TryParse(value, out var id) && id != Guid.Empty
        ? id : throw Error(StatusCode.InvalidArgument, "El identificador de reporte no es válido.");
    private static RpcException Error(StatusCode code, string message) => new(new Status(code, message));
}
