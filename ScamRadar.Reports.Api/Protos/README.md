# Contratos protobuf

Esta carpeta contiene las definiciones fuente de los servicios gRPC; el proyecto compila clases de servidor desde ambos archivos.

- `reports.proto`: paquete legacy `reports`, tipos de detalle/historial y operaciones conservadas. Las lecturas por dominio no requieren identidad interna.
- `report_workflow.proto`: paquete `scamradar.reports.v1`; importa tipos legacy de estado y declara mensajes para creación, lectura privada, listado de pendientes e historial de revisiones, junto con los RPC `CreateReport`, `GetReport`, `ListPendingReports` y `ReviewReport`.

Los nombres y números de campo del `.proto` son la fuente del contrato binario. La versión de esquema del evento RabbitMQ no es la versión del paquete gRPC. Ver [../../docs/report-workflow.md](../../docs/report-workflow.md) para identidad y semántica.
