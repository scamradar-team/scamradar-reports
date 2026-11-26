using Microsoft.EntityFrameworkCore;
using ScamRadar.Reports.Api.Models;

namespace ScamRadar.Reports.Api.Migrations;

// Modelo congelado del esquema de 20261126000000, independiente de la configuración de ejecución.
internal static class ReportWorkflowSnapshot
{
    internal static void Build(ModelBuilder model)
    {
        model.HasAnnotation("ProductVersion", "8.0.8").HasAnnotation("Relational:MaxIdentifierLength", 63);
        model.UseIdentityByDefaultColumns();
        var report = model.Entity<Report>();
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
        report.Property(item => item.OwnerId).HasColumnName("owner_id");
        report.Property(item => item.Description).HasColumnName("description").HasMaxLength(5000).HasDefaultValue("").IsRequired();
        report.Property(item => item.Version).HasColumnName("version").HasDefaultValue(1).IsConcurrencyToken();
        report.HasIndex(item => new { item.Status, item.CreatedAt, item.Id }).HasDatabaseName("ix_reports_pending");
        var review = model.Entity<ReportReview>();
        review.ToTable("report_reviews");
        review.HasKey(item => item.Id);
        review.Property(item => item.Id).HasColumnName("id").ValueGeneratedNever();
        review.Property(item => item.ReportId).HasColumnName("report_id");
        review.Property(item => item.ReviewerId).HasColumnName("reviewer_id");
        review.Property(item => item.Decision).HasColumnName("decision").HasConversion<string>().HasMaxLength(20);
        review.Property(item => item.Reason).HasColumnName("reason").HasMaxLength(2000).IsRequired();
        review.Property(item => item.ReviewedAt).HasColumnName("reviewed_at");
        review.Property(item => item.PreviousVersion).HasColumnName("previous_version");
        review.HasIndex(item => item.ReportId).IsUnique().HasDatabaseName("ix_report_reviews_report");
        report.HasMany(item => item.Reviews).WithOne().HasForeignKey(item => item.ReportId).OnDelete(DeleteBehavior.Restrict);
        var message = model.Entity<ReportOutboxEvent>();
        message.ToTable("report_outbox");
        message.HasKey(item => item.EventId);
        message.Property(item => item.EventId).HasColumnName("event_id").ValueGeneratedNever();
        message.Property(item => item.ReportId).HasColumnName("report_id");
        message.Property(item => item.Domain).HasColumnName("domain").HasMaxLength(253).IsRequired();
        message.Property(item => item.CorrelationId).HasColumnName("correlation_id").HasMaxLength(128).IsRequired();
        message.Property(item => item.OccurredAt).HasColumnName("occurred_at");
        message.Property(item => item.PublishedAt).HasColumnName("published_at");
        message.Property(item => item.NextAttemptAt).HasColumnName("next_attempt_at");
        message.Property(item => item.Attempts).HasColumnName("attempts");
        message.HasIndex(item => item.ReportId).IsUnique().HasDatabaseName("ix_report_outbox_report");
        message.HasOne<Report>().WithMany().HasForeignKey(item => item.ReportId).OnDelete(DeleteBehavior.Restrict);
    }
}
