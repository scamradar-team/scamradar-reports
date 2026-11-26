import time
import uuid
import grpc
import pytest
from Protos import reports_pb2
from support import (
    database_connection, event_queue, identity, metadata, new_review, receive_event,
)


def test_validation_emits_interoperable_event_once(channel, callers, report_factory, event_queue):
    report = report_factory(callers["user"])
    first = new_review(report, reports_pb2.VALIDATED, callers["admin"],
                       reason="Verificado", stub=channel)
    second = new_review(report, reports_pb2.VALIDATED, callers["admin"],
                        reason="Verificado", stub=channel)
    assert first.version == second.version == 2
    assert first.reviews[0].reviewed_at == second.reviews[0].reviewed_at
    retries = [
        dict(reason="Motivo distinto"),
        dict(decision=reports_pb2.DISCARDED),
        dict(expected=2),
        dict(caller=identity("ADMIN")),
    ]
    for change in retries:
        options = {"reason": "Verificado", "decision": reports_pb2.VALIDATED,
                   "expected": 1, "caller": callers["admin"]}
        options.update(change)
        with pytest.raises(grpc.RpcError) as error:
            new_review(report, options["decision"], options["caller"],
                       reason=options["reason"], expected=options["expected"], stub=channel)
        assert error.value.code() == grpc.StatusCode.ABORTED
    event = receive_event(event_queue)
    assert event["eventType"] == "ReportValidated"
    assert event["schemaVersion"] == 1
    assert event["correlationId"] == callers["admin"]["correlationId"]
    assert event["payload"] == {"reportId": report.id, "domain": report.domain}
    assert event["occurredAt"]
    time.sleep(1)
    assert receive_event(event_queue, timeout=1) is None
    with database_connection() as connection, connection.cursor() as cursor:
        cursor.execute("SELECT count(*), count(published_at) FROM report_outbox WHERE report_id = %s",
                       (uuid.UUID(report.id),))
        assert cursor.fetchone() == (1, 1)


def test_discard_does_not_emit_event(channel, callers, report_factory, event_queue):
    report = report_factory(callers["user"])
    new_review(report, reports_pb2.DISCARDED, callers["admin"],
               reason="Sin evidencia suficiente", stub=channel)
    assert receive_event(event_queue, timeout=2) is None
    with database_connection() as connection, connection.cursor() as cursor:
        cursor.execute("SELECT count(*) FROM report_outbox WHERE report_id = %s",
                       (uuid.UUID(report.id),))
        assert cursor.fetchone() == (0,)
