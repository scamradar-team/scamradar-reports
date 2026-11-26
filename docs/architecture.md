# Arquitectura de ScamRadar Reports

El microservicio usa ASP.NET Core para alojar dos servicios gRPC, EF Core/Npgsql para PostgreSQL y RabbitMQ para entregar el evento de validación. La API de reportes legacy permanece separada del contrato de flujo añadido en `scamradar.reports.v1`.

## Componentes

- `ScamRadar.Reports.Api/Program.cs`: registra contexto, normalizador, identidad, servicios gRPC, dispatcher y worker de outbox. El argumento `--migrate-only` ejecuta migraciones y termina.
- `ScamRadar.Reports.Api/Protos/`: contiene `reports.proto` (contrato preservado) y `report_workflow.proto` (extensión versionada).
- `ScamRadar.Reports.Api/Services/ReportsService*.cs`: consultas y operación administrativa legacy.
- `ScamRadar.Reports.Api/Services/ReportWorkflow*.cs`: creación, lectura, listado pendiente y revisión con control de versión.
- `ScamRadar.Reports.Api/Services/ReportOutbox*.cs`: selección, bloqueo y entrega de eventos persistidos.
- `ScamRadar.Reports.Api/Data/` y `Models/`: mapeo EF Core y entidades del dominio/persistencia.
- `ScamRadar.Reports.Api/Security/`: lectura y validación de identidad transportada en metadata interna.
- `ScamRadar.Reports.Api/Validators/`: normalización IDN y validación de dominio/estado.
- `ScamRadar.Reports.Api/Migrations/`: evolución del esquema PostgreSQL.
- `ScamRadar.Reports.Tests/`: pruebas unitarias y de servicio; no representa por sí sola verificación de integración con infraestructura real.

## Límites de los contratos

Los métodos `NormalizeDomain`, `GetReportDetail` y `ListReportHistory` siguen en el paquete `reports`. Conservan su acceso sin metadata de identidad y no devuelven los campos nuevos de descripción ni propietario. Son interfaces legacy; no deben confundirse con las operaciones privadas del nuevo flujo.

El servicio `scamradar.reports.v1.ReportWorkflow` recibe identidad autenticada en metadata interna para crear y leer reportes. La revisión requiere rol `ADMIN`. El BFF debe proporcionar la identidad del usuario autenticado; no debe aceptar del cliente el propietario como argumento. Para el RPC legacy `ReviewAdministrative`, el revisor indicado por el cliente no es autoridad: se ignora y se requiere identidad administrativa válida.

## Revisión y consistencia

Una revisión cambia un reporte de `PENDING` a `VALIDATED` o `DISCARDED`, guarda motivo, fecha, revisor y versión anterior, y aumenta la versión del reporte. EF Core usa `version` como token de concurrencia. La revisión y su fila de outbox se guardan con un único `SaveChanges`; la entrega de red ocurre después del commit.

Una repetición equivalente del mismo administrador, decisión, motivo y versión esperada devuelve el resultado ya persistido con la misma versión, fecha y evento. Una repetición distinta o una carrera de versión devuelve `ABORTED`. Si la entrega no se confirma, el estado sigue persistido y el RPC informa `UNAVAILABLE`; una repetición equivalente no crea otra revisión ni otro `eventId`.

## Evento y transporte

Solo `VALIDATED` produce el evento `ReportValidated` versión de esquema 1. La fila de outbox permite recuperar mensajes no confirmados tras una interrupción. El dispatcher bloquea la fila PostgreSQL con `FOR UPDATE`, limita a cinco los intentos de entrega por evento y el transporte permite hasta tres intentos por entrega. El worker consulta lotes de hasta 20 filas cada cinco segundos. La política completa, esquema y límite operativo están en [report-workflow.md](report-workflow.md).

El productor declara únicamente el exchange durable topic `scamradar.events` y publica persistentemente con `mandatory` y confirmación del broker, usando la clave `report.validated.v1`. La cola la declaran los consumidores. El ACK confirma aceptación del broker, no procesamiento del consumidor.

## Ejecución y validación

La configuración de base de datos y migraciones se explica en [database.md](database.md). Los comandos locales de build/test y Docker deben considerarse instrucciones, no evidencia de que se hayan ejecutado en esta rama. La validación integral de la tarea queda pendiente hasta contar con la configuración de pruebas Docker y revisar los resultados de integración.
