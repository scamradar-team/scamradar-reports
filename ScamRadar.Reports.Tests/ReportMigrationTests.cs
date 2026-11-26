using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using ScamRadar.Reports.Api.Data;

namespace ScamRadar.Reports.Tests;

public sealed class ReportMigrationTests
{
    [Fact]
    public void MigrationSnapshotMatchesTheCurrentPostgresSchema()
    {
        using var database = new ReportsDbContext(new DbContextOptionsBuilder<ReportsDbContext>()
            .UseNpgsql("Host=unused;Database=unused;Username=unused;Password=unused").Options);
        var snapshot = database.GetService<IMigrationsAssembly>().ModelSnapshot!.Model;
        var previous = database.GetService<IModelRuntimeInitializer>().Initialize(snapshot, designTime: true);
        var current = database.GetService<IDesignTimeModel>().Model;
        var changes = database.GetService<IMigrationsModelDiffer>()
            .GetDifferences(previous.GetRelationalModel(), current.GetRelationalModel());
        Assert.True(changes.Count == 0, string.Join("; ", changes.Select(change => change is ColumnOperation column
            ? $"{change.GetType().Name}: {column.Table}.{column.Name}, nullable={column.IsNullable}"
            : change.GetType().Name)));
    }
}
