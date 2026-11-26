from concurrent.futures import ThreadPoolExecutor
import time
import uuid

import grpc
from Protos import report_workflow_pb2 as workflow_pb2
from Protos import reports_pb2
from support import database_connection, event_queue, metadata, receive_event


def test_competing_reviews_have_one_terminal_effect(channel, callers, report_factory, event_queue):
    report = report_factory(callers["user"])
    decisions = [reports_pb2.VALIDATED, reports_pb2.DISCARDED]
    def review(decision):
        return channel.ReviewReport(
            workflow_pb2.ReviewReportRequest(
                report_id=report.id, decision=decision, reason=f"Decisión {decision}",
                expected_version=1,
            ),
            metadata=metadata(callers["admin"]),
        )

    with ThreadPoolExecutor(max_workers=2) as pool:
        futures = [pool.submit(review, decision) for decision in decisions]
    outcomes = []
    for future in futures:
        try:
            outcomes.append(future.result())
        except grpc.RpcError as error:
            outcomes.append(error.code())
    successful = [item for item in outcomes if not isinstance(item, grpc.StatusCode)]
    failures = [item for item in outcomes if isinstance(item, grpc.StatusCode)]
    assert len(successful) == 1
    assert failures == [grpc.StatusCode.ABORTED]
    saved = channel.GetReport(workflow_pb2.GetReportRequest(id=report.id),
                              metadata=metadata(callers["admin"]))
    assert saved.version == 2
    assert len(saved.reviews) == 1
    with database_connection() as connection, connection.cursor() as cursor:
        cursor.execute("SELECT count(*) FROM report_reviews WHERE report_id = %s",
                       (uuid.UUID(report.id),))
        assert cursor.fetchone()[0] == 1
        cursor.execute("SELECT count(*) FROM report_outbox WHERE report_id = %s",
                       (uuid.UUID(report.id),))
        assert cursor.fetchone()[0] == int(saved.status == reports_pb2.VALIDATED)
    event = receive_event(event_queue, timeout=3)
    assert (event is not None) == (saved.status == reports_pb2.VALIDATED)


def test_identical_concurrent_reviews_are_idempotent(
    channel, callers, report_factory, event_queue
):
    report = report_factory(callers["user"])
    request = workflow_pb2.ReviewReportRequest(
        report_id=report.id,
        decision=reports_pb2.VALIDATED,
        reason="Verificado en paralelo",
        expected_version=1,
    )

    def review():
        return channel.ReviewReport(request, metadata=metadata(callers["admin"]))

    with ThreadPoolExecutor(max_workers=2) as pool:
        futures = [pool.submit(review) for _ in range(2)]
        results = [future.result() for future in futures]

    assert [result.version for result in results] == [2, 2]
    assert results[0].reviews[0].reviewed_at == results[1].reviews[0].reviewed_at
    saved = channel.GetReport(
        workflow_pb2.GetReportRequest(id=report.id),
        metadata=metadata(callers["admin"]),
    )
    assert saved.version == 2
    assert len(saved.reviews) == 1

    with database_connection() as connection, connection.cursor() as cursor:
        cursor.execute("SELECT count(*) FROM report_reviews WHERE report_id = %s",
                       (uuid.UUID(report.id),))
        assert cursor.fetchone()[0] == 1
        cursor.execute("SELECT count(*), count(published_at) FROM report_outbox WHERE report_id = %s",
                       (uuid.UUID(report.id),))
        assert cursor.fetchone() == (1, 1)

    event = receive_event(event_queue)
    assert event["eventType"] == "ReportValidated"
    assert event["payload"]["reportId"] == report.id
    time.sleep(1)
    assert receive_event(event_queue, timeout=1) is None
