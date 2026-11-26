import grpc
import uuid
from Protos import report_workflow_pb2 as workflow_pb2
from Protos import reports_pb2
from support import database_connection, metadata, new_review, rpc_code


def test_only_admin_can_review(channel, callers, report_factory):
    report = report_factory(callers["user"])
    assert rpc_code(lambda: new_review(
        report, reports_pb2.VALIDATED, callers["user"], stub=channel
    )) == grpc.StatusCode.PERMISSION_DENIED
    saved = channel.GetReport(workflow_pb2.GetReportRequest(id=report.id),
                              metadata=metadata(callers["user"]))
    assert saved.status == reports_pb2.PENDING
    assert saved.version == 1


def test_legacy_administrative_review_also_requires_admin(read_stub, callers, report_factory):
    report = report_factory(callers["user"])
    request = reports_pb2.ReviewAdministrativeRequest(
        report_id=report.id,
        status=reports_pb2.VALIDATED,
        reviewer="usuario",
        comment="Sin permiso",
    )
    assert rpc_code(lambda: read_stub.ReviewAdministrative(
        request, metadata=metadata(callers["user"])
    )) == grpc.StatusCode.PERMISSION_DENIED


def test_invalid_review_input(channel, callers, report_factory):
    report = report_factory(callers["user"])
    invalid = workflow_pb2.ReviewReportRequest(
        report_id=report.id, decision=reports_pb2.PENDING, reason="motivo", expected_version=1
    )
    assert rpc_code(lambda: channel.ReviewReport(
        invalid, metadata=metadata(callers["admin"])
    )) == grpc.StatusCode.INVALID_ARGUMENT


def test_review_persists_to_postgres_and_migration_completed(channel, callers, report_factory):
    report = report_factory(callers["user"])
    result = new_review(report, reports_pb2.DISCARDED, callers["admin"],
                        reason="Duplicado", stub=channel)
    assert result.version == 2
    with database_connection() as connection, connection.cursor() as cursor:
        cursor.execute("SELECT status, version, owner_id FROM reports WHERE id = %s",
                       (uuid.UUID(report.id),))
        assert cursor.fetchone() == ("Discarded", 2, uuid.UUID(callers["user"]["subjectId"]))
        cursor.execute("SELECT decision, reason, previous_version FROM report_reviews WHERE report_id = %s",
                       (uuid.UUID(report.id),))
        assert cursor.fetchone() == ("Discarded", "Duplicado", 1)
        cursor.execute('SELECT "MigrationId" FROM "__EFMigrationsHistory" ORDER BY "MigrationId"')
        migrations = [row[0] for row in cursor.fetchall()]
    assert "20261126000000_ReportWorkflow" in migrations


def test_legacy_summary_separates_pending_and_validated(
    channel, read_stub, callers, report_factory, event_queue
):
    domain = "summary-fixture.example"
    report_factory(callers["user"], domain)
    validated = report_factory(callers["other"], domain)
    new_review(validated, reports_pb2.VALIDATED, callers["admin"], stub=channel)
    response = read_stub.ListReportHistory(
        reports_pb2.ReportHistoryRequest(domain=domain, page_size=20)
    )
    assert response.total_count == 2
    assert response.pending_count == 1
    assert response.validated_count == 1
    assert [item.review_status for item in response.pending_items] == [reports_pb2.PENDING]
    assert [item.review_status for item in response.validated_items] == [reports_pb2.VALIDATED]
