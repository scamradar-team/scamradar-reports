using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ScamRadar.Reports.Api.Data;

namespace ScamRadar.Reports.Api.Migrations;

[DbContext(typeof(ReportsDbContext))]
[Migration("20261126000000_ReportWorkflow")]
public sealed class ReportWorkflowMigration : Migration
{
    protected override void BuildTargetModel(ModelBuilder modelBuilder) => ReportWorkflowSnapshot.Build(modelBuilder);

    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE reports
            ADD COLUMN owner_id uuid NULL,
            ADD COLUMN description character varying(5000) NOT NULL DEFAULT '',
            ADD COLUMN version integer NOT NULL DEFAULT 1;
        CREATE INDEX ix_reports_pending ON reports(status, created_at, id);
        CREATE TABLE report_reviews (
            id uuid NOT NULL CONSTRAINT "PK_report_reviews" PRIMARY KEY,
            report_id uuid NOT NULL REFERENCES reports(id) ON DELETE RESTRICT,
            reviewer_id uuid NULL,
            decision character varying(20) NOT NULL,
            reason character varying(2000) NOT NULL,
            reviewed_at timestamp with time zone NOT NULL,
            previous_version integer NOT NULL
        );
        CREATE UNIQUE INDEX ix_report_reviews_report ON report_reviews(report_id);
        INSERT INTO report_reviews(id, report_id, decision, reason, reviewed_at, previous_version)
            SELECT id, id, status, review_reason, reviewed_at, 1 FROM reports
            WHERE status IN ('Validated', 'Discarded') AND reviewed_at IS NOT NULL AND review_reason IS NOT NULL;
        UPDATE reports SET version = 2 WHERE id IN (SELECT report_id FROM report_reviews);
        CREATE TABLE report_outbox (
            event_id uuid NOT NULL CONSTRAINT "PK_report_outbox" PRIMARY KEY,
            report_id uuid NOT NULL REFERENCES reports(id) ON DELETE RESTRICT,
            domain character varying(253) NOT NULL,
            correlation_id character varying(128) NOT NULL,
            occurred_at timestamp with time zone NOT NULL,
            published_at timestamp with time zone NULL,
            next_attempt_at timestamp with time zone NULL,
            attempts integer NOT NULL
        );
        CREATE UNIQUE INDEX ix_report_outbox_report ON report_outbox(report_id);
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP TABLE report_outbox;
        DROP TABLE report_reviews;
        DROP INDEX ix_reports_pending;
        ALTER TABLE reports DROP COLUMN owner_id, DROP COLUMN description, DROP COLUMN version;
        """);
}
