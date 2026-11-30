#!/bin/sh
set -eu
mkdir -p /tmp/generated/Protos
touch /tmp/generated/Protos/__init__.py
python -m grpc_tools.protoc \
  -I/workspace/protos \
  --python_out=/tmp/generated \
  --grpc_python_out=/tmp/generated \
  /workspace/protos/Protos/reports.proto \
  /workspace/protos/Protos/report_workflow.proto
python -c 'import socket, time; deadline = time.monotonic() + 30
while time.monotonic() < deadline:
    try:
        with socket.create_connection(("rabbitmq", 5672), timeout=1): break
    except OSError:
        time.sleep(0.5)'
pytest -q /workspace/tests/integration
