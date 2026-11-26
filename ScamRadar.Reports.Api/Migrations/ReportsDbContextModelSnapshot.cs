using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using ScamRadar.Reports.Api.Data;

namespace ScamRadar.Reports.Api.Migrations;

[DbContext(typeof(ReportsDbContext))]
partial class ReportsDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder) => ReportWorkflowSnapshot.Build(modelBuilder);
}
