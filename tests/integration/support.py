import json
import os
import time
import uuid

import grpc
import pika
import psycopg
import pytest
from Protos import report_workflow_pb2 as workflow_pb2
from Protos import report_workflow_pb2_grpc as workflow_grpc
from Protos import reports_pb2
from Protos import reports_pb2_grpc as reports_grpc

TOKEN = os.environ["REPORTS_INTERNAL_TOKEN"]
GRPC_TARGET = os.getenv("REPORTS_GRPC_TARGET", "reports:8080")
EXCHANGE = "scamradar.events"
ROUTING_KEY = "report.validated.v1"


def identity(role="USER", subject=None):
    return {
        "subjectId": str(subject or uuid.uuid4()),
        "role": role,
        "correlationId": str(uuid.uuid4()),
        "authVersion": 1,
    }


def metadata(caller=None, token=TOKEN):
    caller = caller or identity()
    return (
        ("x-internal-token", token),
        ("x-scamradar-identity", json.dumps(caller)),
        ("x-correlation-id", caller["correlationId"]),
    )


class BoundedStub:
    def __init__(self, stub):
        self._stub = stub

    def __getattr__(self, method):
        rpc = getattr(self._stub, method)

        def call(request, *args, **kwargs):
            kwargs.setdefault("timeout", 20)
            return rpc(request, *args, **kwargs)

        return call


def rabbit_connection():
    credentials = pika.PlainCredentials(os.environ["RABBITMQ_USER"], os.environ["RABBITMQ_PASSWORD"])
    return pika.BlockingConnection(pika.ConnectionParameters("rabbitmq", credentials=credentials))


def database_connection():
    return psycopg.connect(
        host="postgres",
        dbname="scamradar_reports_test",
        user="scamradar_test",
        password=os.environ["TEST_DATABASE_PASSWORD"],
    )


@pytest.fixture(scope="session")
def channel():
    connection = grpc.insecure_channel(GRPC_TARGET)
    grpc.channel_ready_future(connection).result(timeout=90)
    yield BoundedStub(workflow_grpc.ReportWorkflowStub(connection))
    connection.close()


@pytest.fixture(scope="session")
def read_stub():
    connection = grpc.insecure_channel(GRPC_TARGET)
    grpc.channel_ready_future(connection).result(timeout=90)
    yield BoundedStub(reports_grpc.ReportsStub(connection))
    connection.close()


@pytest.fixture
def callers():
    return {"user": identity(), "other": identity(), "admin": identity("ADMIN")}


@pytest.fixture
def report_factory(channel):
    def create(caller, domain=None):
        request = workflow_pb2.CreateReportRequest(
            domain=domain or f"{uuid.uuid4().hex}.example",
            description="Aviso de prueba de integración",
            declared_seller="Comercio de prueba",
        )
        return channel.CreateReport(request, metadata=metadata(caller))
    return create


@pytest.fixture
def event_queue():
    name = f"integration-report-{uuid.uuid4().hex}"
    connection = rabbit_connection()
    channel = connection.channel()
    channel.exchange_declare(EXCHANGE, exchange_type="topic", durable=True)
    channel.queue_declare(name, durable=True)
    channel.queue_bind(name, EXCHANGE, ROUTING_KEY)
    connection.close()
    yield name
    connection = rabbit_connection()
    connection.channel().queue_delete(name)
    connection.close()


def receive_event(queue, timeout=10):
    deadline = time.monotonic() + timeout
    connection = rabbit_connection()
    channel = connection.channel()
    while time.monotonic() < deadline:
        method, _, body = channel.basic_get(queue, auto_ack=True)
        if method:
            connection.close()
            return json.loads(body)
        time.sleep(0.2)
    connection.close()
    return None


def new_review(report, decision, caller, reason="Revisión de prueba", expected=1, stub=None):
    request = workflow_pb2.ReviewReportRequest(
        report_id=report.id,
        decision=decision,
        reason=reason,
        expected_version=expected,
    )
    return stub.ReviewReport(request, metadata=metadata(caller))


def rpc_code(call):
    with pytest.raises(grpc.RpcError) as error:
        call()
    return error.value.code()


def pending_request(page_size=50, page_token=0):
    return workflow_pb2.PendingReportsRequest(page_size=page_size, page_token=page_token)


def terminal_decisions():
    return reports_pb2.VALIDATED, reports_pb2.DISCARDED
