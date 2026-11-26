# Flujo de creación y revisión de reportes

Este documento describe la extensión `scamradar.reports.v1` de SR-T010. No reemplaza ni amplía las lecturas legacy por dominio. El flujo nuevo guarda reportes con propietario, descripción e historial administrativo y emite un evento versionado al validar.

## Contrato gRPC

`ScamRadar.Reports.Api/Protos/report_workflow.proto` define el paquete `scamradar.reports.v1`, importa los tipos de estado del paquete legacy `reports` y ofrece:

| RPC | Propósito y resultado |
| --- | --- |
| `CreateReport` | Recibe dominio, descripción y vendedor declarado; asigna como propietario el `subjectId` autenticado y devuelve el registro creado en `PENDING`, versión 1. |
| `GetReport` | Devuelve el reporte y su historial si el llamador es propietario o `ADMIN`; si no está disponible para ese usuario devuelve `NOT_FOUND`. |
| `ListPendingReports` | Requiere `ADMIN`; devuelve una página de reportes pendientes y token de continuación por offset. Tamaño omitido equivale a 20; el máximo es 100. |
| `ReviewReport` | Requiere `ADMIN`, decisión `VALIDATED` o `DISCARDED`, motivo y `expected_version`; devuelve el reporte con revisión registrada. |

Los campos de entrada/retorno y números de campo son los definidos en el `.proto`, que es la fuente del contrato de serialización. El estado terminal es una única transición desde `PENDING`.

## Identidad interna y permisos

Cada RPC nuevo exige exactamente una metadata `x-internal-token` y una metadata `x-scamradar-identity` en JSON. El token debe coincidir con `REPORTS_INTERNAL_TOKEN`, configurado en el proceso con al menos 24 caracteres. La identidad requiere `subjectId` UUID no vacío, `role` igual a `USER` o `ADMIN`, `correlationId` no vacío de hasta 128 caracteres y `authVersion` igual a 1. Si está presente `x-correlation-id`, debe coincidir con el valor del JSON. Metadata duplicada, ausente o mal formada se rechaza.

`UNAUTHENTICATED` representa token/identidad ausentes o inválidos; si el secreto interno no está configurado o es demasiado corto se devuelve `UNAVAILABLE`; una operación administrativa solicitada como `USER` devuelve `PERMISSION_DENIED`. El propietario se toma solo del `subjectId` verificado y transmitido por el BFF; nunca del request del cliente. El token compartido es una frontera entre servicios y no reemplaza la autenticación de usuario hecha por el BFF.

`ReviewAdministrative` pertenece al contrato legacy. Aunque su solicitud incluya un revisor o comentario, no confía en un revisor enviado por el cliente: exige metadata interna `ADMIN` y registra como revisor el `subjectId` autenticado.

## Datos, migración y concurrencia

`Report.OwnerId` es nullable para conservar reportes históricos. Los reportes nuevos almacenan `Description`, `OwnerId` y `Version`; su descripción no se añade a las respuestas legacy. `ReportReview` registra decisión, motivo, fecha, identificador de revisor y `PreviousVersion`. `ReportOutboxEvent` guarda el identificador estable del evento, reporte, dominio, correlación, fecha y estado de entrega.

La migración `20261126000000_ReportWorkflow` agrega esas columnas y crea `report_reviews` y `report_outbox`. Los reportes ya revisados se copian al historial cuando poseen estado, motivo y fecha; su versión pasa a 2, el propietario queda nulo y la descripción toma el valor vacío. Esta migración no reconstruye eventos históricos para filas previamente validadas.

La versión es token de concurrencia optimista. `ReviewReport` compara `expected_version` con la versión leída, registra la versión anterior e incrementa la actual. La revisión y el outbox se persisten juntos en `SaveChanges`. Las fechas se fijan con precisión de microsegundos, igual a PostgreSQL, antes de persistir y responder. Si dos revisiones compiten, una puede confirmar y la otra recibe `ABORTED`.

## Idempotencia y errores

Si el reporte ya fue revisado, se considera repetición equivalente solo cuando coinciden administrador autenticado, decisión, motivo normalizado y `expected_version` original. La respuesta usa el estado almacenado, la fecha original y la versión actual; el evento interno conserva el mismo `eventId`. Diferencias en cualquiera de esos datos producen `ABORTED`. El RPC legacy omite la comprobación de `expected_version`, pero conserva la comparación de actor, decisión y motivo.

Después del guardado, si el evento aún no se entregó y no corresponde todavía el próximo intento, o se agotan los intentos inmediatos, `ReviewReport` devuelve `UNAVAILABLE` con estado persistido. Repetir exactamente la solicitud reintenta la misma fila y no crea otra revisión ni otro identificador de evento. Otros códigos incluyen `INVALID_ARGUMENT` para campos inválidos y `NOT_FOUND` para registros no disponibles.

## Evento y reintentos

Solo una transición a `VALIDATED` agrega una fila de outbox. El productor envía un mensaje JSON con este sobre:

```json
{
  "eventId": "uuid estable",
  "eventType": "ReportValidated",
  "schemaVersion": 1,
  "occurredAt": "fecha y hora UTC",
  "correlationId": "correlación de la solicitud",
  "payload": { "reportId": "uuid", "domain": "example.com" }
}
```

Se publica en el exchange topic durable `scamradar.events`, con routing key `report.validated.v1`; mensaje persistente, `mandatory` y confirmación del broker. El productor no declara una cola. Cada consumidor debe crear y enlazar su propia cola, deduplicar por `eventId` y tolerar entrega repetida en casos de timeout ambiguo. No se publica evento para `DISCARDED`.

El dispatcher reclama/bloquea la fila con PostgreSQL `SELECT ... FOR UPDATE`. Registra como máximo cinco intentos del dispatcher por evento; cada intento de transporte permite hasta tres intentos con timeout de 5 segundos por defecto. Al fallar, `next_attempt_at` usa espera exponencial de 2, 4, 8, 16 y 32 segundos. El worker despierta cada cinco segundos y procesa lotes de hasta 20 eventos elegibles.

Una fila que llega a cinco intentos queda pendiente en PostgreSQL y no vuelve a ser elegible automáticamente. Requiere diagnóstico y acción operativa manual; no hay garantía documentada de reintento infinito, alerta automática ni interfaz de redrive. La confirmación solo acredita aceptación de RabbitMQ, no consumo o aplicación downstream.

## Consultas legacy conservadas

`NormalizeDomain`, `GetReportDetail` y `ListReportHistory` siguen sin metadata de identidad. Mantienen la normalización de dominio, paginación y filtrado de estados activos ya existentes. No devuelven la nueva descripción ni información del propietario; esta condición evita ampliar accidentalmente la superficie pública existente.

## Configuración

Además de las variables de PostgreSQL y RabbitMQ indicadas en el README, configurar `REPORTS_INTERNAL_TOKEN` desde un proveedor seguro. No guardar el token ni credenciales en el repositorio, imagen o logs. `RABBITMQ_EXCHANGE`, `RABBITMQ_ROUTING_KEY`, `RABBITMQ_MAX_ATTEMPTS`, `RABBITMQ_TIMEOUT_SECONDS` y `RABBITMQ_RETRY_DELAY_MS` controlan intercambio/clave y los intentos del transporte; el máximo de cinco del dispatcher es una política fija de la outbox.

## Validación

`Dockerfile.test` ejecuta la solución .NET en Release con Coverlet y umbral de 60 % de líneas agregadas. Desde la raíz: `docker build -f Dockerfile.test -t scamradar-reports-tests .`.

`compose.test.yaml` ejecuta el flujo de integración con PostgreSQL y RabbitMQ en red privada. Requiere un archivo local con `TEST_DATABASE_PASSWORD`, `RABBITMQ_USER`, `RABBITMQ_PASSWORD` y `REPORTS_INTERNAL_TOKEN`; comando: `docker compose --env-file <archivo-local> -f compose.test.yaml up --build --abort-on-container-exit --exit-code-from integration-tests`. El almacenamiento de PostgreSQL es temporal y no se publican puertos.

Los resultados comprobados, alcance y reproducción están en [report-verification.md](report-verification.md).
