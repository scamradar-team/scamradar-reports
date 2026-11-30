# ScamRadar Reports

ScamRadar Reports es un microservicio de C# construido con ASP.NET Core, gRPC, Entity Framework Core y PostgreSQL. Gestiona reportes de dominios, consultas legacy de antecedentes por dominio y un flujo autenticado de creación, consulta por propietario y revisión administrativa.

## Propósito

- Registrar reportes de actividad sospechosa por dominio.
- Normalizar y consultar dominios antes de comparar antecedentes.
- Recuperar detalles y historial de un reporte para análisis interno.
- Mantener reportes nuevos en estado `PENDING` hasta una decisión administrativa `VALIDATED` o `DISCARDED`, conservando el motivo y el historial de revisión.
- Emitir `ReportValidated` mediante un outbox PostgreSQL y RabbitMQ solo para reportes validados.

## Estructura del proyecto

- `ScamRadar.Reports.Api/Protos/reports.proto`: contrato gRPC del servicio `Reports`.
- `ScamRadar.Reports.Api/Services/ReportsService.cs`: implementación del servicio.
- `ScamRadar.Reports.Api/Models/`: modelos de conexión, estado de revisión y configuración.
- `ScamRadar.Reports.Api/Migrations/`: cambios versionados del esquema PostgreSQL.
- `ScamRadar.Reports.Api/Validators/`: validación y normalización de dominios.
- `ScamRadar.Reports.Tests/`: pruebas de configuración y validación del contrato.

La arquitectura y los métodos principales están en [docs/architecture.md](docs/architecture.md). El contrato, la identidad interna, las reglas de revisión y la entrega de eventos se describen en [docs/report-workflow.md](docs/report-workflow.md). La configuración de PostgreSQL y las migraciones se documentan en [docs/database.md](docs/database.md).

## Requisitos locales

- .NET SDK 8.0+
- Docker Desktop con Docker Compose disponible

## Levantar PostgreSQL con Docker Compose

Desde la raíz del repositorio. Configure primero los valores de acceso como variables del entorno; no se guardan en archivos versionados:

```bash
export POSTGRES_PASSWORD="<secreto>"
export RABBITMQ_USER="<usuario>"
export RABBITMQ_PASSWORD="<secreto>"
docker compose up -d postgres rabbitmq
```

PostgreSQL y RabbitMQ usan almacenamiento persistente. Los puertos predeterminados son `5432`, `5672` y `15672` (consola de administración RabbitMQ). Se pueden cambiar con `POSTGRES_HOST_PORT`, `RABBITMQ_HOST_PORT` y `RABBITMQ_MANAGEMENT_HOST_PORT`. Para conectar la API local, configure `RABBITMQ_HOST=localhost`; dentro de una red de Compose, use `RABBITMQ_HOST=rabbitmq`.

`POSTGRES_PASSWORD` es obligatorio y debe configurarse en el entorno antes de iniciar Compose y la API. La API lee las credenciales de variables de entorno o de un proveedor de configuración seguro; no hay una contraseña predeterminada.
`RABBITMQ_USER` y `RABBITMQ_PASSWORD` también son obligatorios para Compose. La API requiere `RABBITMQ_HOST`, `RABBITMQ_USER` y `RABBITMQ_PASSWORD` al publicar el primer evento.

Para desarrollo local también se puede guardar la contraseña con User Secrets, fuera del repositorio:

```bash
dotnet user-secrets set "Database:Password" "<tu-secreto>" --project ScamRadar.Reports.Api
```

## Ejecutar la API

```bash
dotnet restore

dotnet build

dotnet run --project ScamRadar.Reports.Api/ScamRadar.Reports.Api.csproj
```

Las migraciones pendientes se aplican desde la raíz con `dotnet ef database update --project ScamRadar.Reports.Api`.
La migración `AddEvidenceReferences` añade `evidence_references` como arreglo `text[]` no nulo; las filas previas reciben un arreglo vacío.

## Ejecutar pruebas

```bash
docker build -f Dockerfile.test --target validation --build-arg COVERAGE_THRESHOLD=60 -t scamradar-reports:validation .
docker build -t scamradar-reports:ci .
```

El target de validación restaura y compila la solución completa y ejecuta xUnit con
Coverlet, exigiendo al menos 60 % de cobertura de líneas. CI usa los mismos dos
comandos y añade la integración real de compose.test.yaml: el primero falla si no
se cumple el umbral; el segundo construye la imagen runtime. `Dockerfile` conserva `runtime` como stage final predeterminado.

Para comprobar que el límite de cobertura provoca un fallo cuando no se alcanza,
se puede probar localmente con 100 %. La construcción del target debe terminar con
error; el override no modifica archivos del repositorio:

```bash
docker build -f Dockerfile.test --target validation --build-arg COVERAGE_THRESHOLD=100 -t scamradar-reports:coverage-negative .
```

La guía [docs/quality.md](docs/quality.md) documenta versiones, automatización, arranque y controles negativos.

## Contratos gRPC

`reports.proto` conserva el contrato anterior. `report_workflow.proto` agrega el paquete `scamradar.reports.v1` y los métodos `CreateReport`, `GetReport`, `ListPendingReports` y `ReviewReport`. La creación y lectura nuevas usan identidad interna; la lectura por propietario/administrador y la revisión administrativa se describen en [docs/report-workflow.md](docs/report-workflow.md).

`NormalizeDomain`, `GetReportDetail` y `ListReportHistory` permanecen como consultas legacy: no exigen metadata de identidad y no exponen la nueva descripción ni el propietario. El comportamiento de consultas por dominio y paginación existente se mantiene.

## Errores de revisión y entrega

- `INVALID_ARGUMENT`: dominio, identificador, paginación, decisión, motivo o versión no válidos.
- `NOT_FOUND`: reporte inexistente o no disponible para el usuario.
- `PERMISSION_DENIED` / `UNAUTHENTICATED`: rol o metadata interna no válidos.
- `ABORTED`: conflicto de versión o repetición de una revisión diferente.
- `UNAVAILABLE`: la revisión está guardada pero su evento todavía no fue confirmado; repetir la misma solicitud no crea otra revisión.
- `INTERNAL`: error inesperado de persistencia o ejecución.

## Evento `ReportValidated`

Al validar un reporte se persiste primero una fila de outbox en la misma transacción que la revisión. El productor publica al exchange durable topic `scamradar.events`, clave `report.validated.v1`; no declara una cola de consumidor. El sobre y la política de reintentos se documentan en [docs/report-workflow.md](docs/report-workflow.md). Descartar un reporte no genera evento.

Las filas que agoten cinco intentos del dispatcher quedan pendientes para revisión operativa manual; el worker no reintenta esas filas indefinidamente. La confirmación del broker no demuestra que un consumidor haya procesado el mensaje.

## Verificación

Para la integración con PostgreSQL y RabbitMQ, prepare un archivo local no versionado con `TEST_DATABASE_PASSWORD`, `RABBITMQ_USER`, `RABBITMQ_PASSWORD` y `REPORTS_INTERNAL_TOKEN`, y ejecute:

```bash
docker compose --env-file <archivo-local> -f compose.test.yaml up --build --abort-on-container-exit --exit-code-from integration-tests
```

La configuración levanta servicios en una red Docker interna sin publicar puertos y usa almacenamiento temporal para PostgreSQL. La evidencia de ejecución está en [report-verification.md](docs/report-verification.md).

`NormalizeDomain`, `GetReportDetail` y `ListReportHistory` aplican la misma normalización: recortan espacios y punto final, convierten dominios internacionales a IDNA y usan minúsculas ASCII. El historial conserva `items` para los clientes actuales y agrega `pending_items` y `validated_items` con sus respectivos recuentos. `total_count` cuenta solo pendientes y validados; los descartados no forman parte de los antecedentes activos. El detalle y cada entrada incluyen `evidence_references`.

Los RPCs devuelven errores gRPC explícitos:

- `INVALID_ARGUMENT`: dominio, identificador, paginación o solicitud de revisión inválidos.
- `NOT_FOUND`: reporte inexistente o no disponible para el usuario.
- `INTERNAL`: error de acceso a PostgreSQL; nunca se devuelve un resultado vacío como si la consulta hubiera sido correcta.
- `UNAVAILABLE`: el cambio del reporte se guardó, pero el evento no pudo entregarse después de agotar los reintentos.

Variables de RabbitMQ disponibles para la API: `RABBITMQ_HOST`, `RABBITMQ_PORT` (5672), `RABBITMQ_USER`, `RABBITMQ_PASSWORD`, `RABBITMQ_EXCHANGE` (`scamradar.events`), `RABBITMQ_ROUTING_KEY` (`report.validated.v1`), `RABBITMQ_MAX_ATTEMPTS` (3 por intento de transporte), `RABBITMQ_TIMEOUT_SECONDS` (5) y `RABBITMQ_RETRY_DELAY_MS` (200). Las credenciales se inyectan desde el entorno o User Secrets; nunca se versionan.

## Seguridad

- No se incluyen contraseñas, tokens ni URIs reales en el repositorio.
- La configuración sensible se resuelve desde variables de entorno del sistema.
- El entorno de desarrollo apunta al contenedor PostgreSQL local por medio de la cadena de conexión del servicio.
- [Cierre de regresión y pipelines (SR-T022)](docs/regression-sr-t022.md)
