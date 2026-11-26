using Microsoft.EntityFrameworkCore;
using ScamRadar.Reports.Api.Models;

namespace ScamRadar.Reports.Api.Data;

public sealed class ReportsDbContext(DbContextOptions<ReportsDbContext> options) : DbContext(options)
{
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<ReportReview> ReportReviews => Set<ReportReview>();
    public DbSet<ReportOutboxEvent> ReportOutbox => Set<ReportOutboxEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ReportWorkflowMapping.Configure(modelBuilder);
        var report = modelBuilder.Entity<Report>();
        report.ToTable("reports");
        report.HasKey(item => item.Id);
        report.Property(item => item.Id).HasColumnName("id").HasColumnType("uuid").ValueGeneratedNever();
        report.Property(item => item.Domain).HasColumnName("domain").HasMaxLength(253).IsRequired();
        report.Property(item => item.OriginalUrl).HasColumnName("original_url").HasMaxLength(2048).IsRequired();
        report.Property(item => item.DeclaredSeller).HasColumnName("declared_seller").HasMaxLength(255).IsRequired();
        report.Property(item => item.EvidenceReferences).HasColumnName("evidence_references")
            .HasColumnType("text[]").HasDefaultValueSql("'{}'::text[]").IsRequired();
        report.Property(item => item.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        report.Property(item => item.ReviewReason).HasColumnName("review_reason").HasMaxLength(2000);
        report.Property(item => item.ReviewedAt).HasColumnName("reviewed_at").HasColumnType("timestamp with time zone");
        report.Property(item => item.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        report.HasIndex(item => item.Domain).HasDatabaseName("ix_reports_domain");
    }
}
