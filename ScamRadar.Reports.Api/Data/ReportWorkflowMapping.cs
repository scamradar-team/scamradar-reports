using Microsoft.EntityFrameworkCore;
using ScamRadar.Reports.Api.Models;

namespace ScamRadar.Reports.Api.Data;

public static class ReportWorkflowMapping
{
    public static void Configure(ModelBuilder model)
    {
        var report = model.Entity<Report>();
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
