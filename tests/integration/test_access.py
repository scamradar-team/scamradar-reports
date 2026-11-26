import uuid

import grpc
from Protos import report_workflow_pb2 as workflow_pb2
from support import TOKEN, metadata, rpc_code


def test_create_read_and_private_ownership(channel, callers, report_factory):
    report = report_factory(callers["user"], " Report.Example. ")
    assert report.domain == "report.example"
    assert report.status == 1
    assert report.version == 1
    assert not report.reviews
    assert channel.GetReport(workflow_pb2.GetReportRequest(id=report.id),
                             metadata=metadata(callers["user"])).id == report.id
    assert rpc_code(lambda: channel.GetReport(
        workflow_pb2.GetReportRequest(id=report.id), metadata=metadata(callers["other"])
    )) == grpc.StatusCode.NOT_FOUND
    assert channel.GetReport(workflow_pb2.GetReportRequest(id=report.id),
                             metadata=metadata(callers["admin"])).id == report.id


def test_invalid_create_and_identifier(channel, callers):
    bad = workflow_pb2.CreateReportRequest(domain="bad domain", description="texto")
    assert rpc_code(lambda: channel.CreateReport(bad, metadata=metadata(callers["user"]))) == grpc.StatusCode.INVALID_ARGUMENT
    missing = workflow_pb2.GetReportRequest(id=str(uuid.uuid4()))
    assert rpc_code(lambda: channel.GetReport(missing, metadata=metadata(callers["user"]))) == grpc.StatusCode.NOT_FOUND
    invalid_id = workflow_pb2.GetReportRequest(id="no-es-uuid")
    assert rpc_code(lambda: channel.GetReport(invalid_id, metadata=metadata(callers["user"]))) == grpc.StatusCode.INVALID_ARGUMENT


def test_missing_token_and_malformed_identity(channel):
    request = workflow_pb2.CreateReportRequest(domain="auth.example", description="texto")
    assert rpc_code(lambda: channel.CreateReport(
        request, metadata=(("x-scamradar-identity", "{}"),)
    )) == grpc.StatusCode.UNAUTHENTICATED
    invalid = (("x-internal-token", "token-de-prueba-incorrecto-largo-0000"),
               ("x-scamradar-identity", "{"))
    assert rpc_code(lambda: channel.CreateReport(request, metadata=invalid)) == grpc.StatusCode.UNAUTHENTICATED
    malformed = (("x-internal-token", TOKEN), ("x-scamradar-identity", "{"))
    assert rpc_code(lambda: channel.CreateReport(request, metadata=malformed)) == grpc.StatusCode.UNAUTHENTICATED


def test_pending_list_is_admin_only(channel, callers, report_factory):
    report_factory(callers["user"])
    request = workflow_pb2.PendingReportsRequest(page_size=50)
    assert rpc_code(lambda: channel.ListPendingReports(
        request, metadata=metadata(callers["user"])
    )) == grpc.StatusCode.PERMISSION_DENIED
    response = channel.ListPendingReports(request, metadata=metadata(callers["admin"]))
    assert response.items
