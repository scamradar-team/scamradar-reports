# ScamRadar Reports

ScamRadar Reports es un microservicio de C# construido con ASP.NET Core, gRPC, Entity Framework Core y PostgreSQL. Su responsabilidad principal es gestionar reportes de dominios, consultar antecedentes por dominio normalizado y soportar la revisión administrativa del equipo.

## Propósito

- Registrar reportes de actividad sospechosa por dominio.
- Normalizar y consultar dominios antes de comparar antecedentes.
- Recuperar detalles y historial de un reporte para análisis interno.
- Permitir la revisión administrativa con estados: pendiente, validado y descartado.
- Publicar cambios de estado de reportes hacia Tracking mediante RabbitMQ.

## Estructura del proyecto

- `ScamRadar.Reports.Api/Protos/reports.proto`: contrato gRPC del servicio `Reports`.
- `ScamRadar.Reports.Api/Services/ReportsService.cs`: implementación del servicio.
- `ScamRadar.Reports.Api/Models/`: modelos de conexión, estado de revisión y configuración.
- `ScamRadar.Reports.Api/Migrations/`: cambios versionados del esquema PostgreSQL.
- `ScamRadar.Reports.Api/Validators/`: validación y normalización de dominios.
- `ScamRadar.Reports.Tests/`: pruebas de configuración y validación del contrato.

La arquitectura y los métodos principales están en [docs/architecture.md](docs/architecture.md). La configuración de PostgreSQL, las migraciones y la comprobación de persistencia se documentan en [docs/database.md](docs/database.md).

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
dotnet test --settings coverlet.runsettings --collect:"XPlat Code Coverage"
```

## Contrato de consultas gRPC

`NormalizeDomain`, `GetReportDetail` y `ListReportHistory` aplican la misma normalización: recortan espacios y punto final y convierten el dominio a minúsculas invariantes. El historial conserva `items` para los clientes actuales y agrega `pending_items` y `validated_items` con sus respectivos recuentos. `total_count` cuenta solo pendientes y validados; los descartados no forman parte de los antecedentes activos. El detalle y cada entrada incluyen `evidence_references`.

Los RPCs devuelven errores gRPC explícitos:

- `INVALID_ARGUMENT`: dominio, identificador, paginación o solicitud de revisión inválidos.
- `NOT_FOUND`: reporte inexistente o reporte que ya no está pendiente para revisión.
- `INTERNAL`: error de acceso a PostgreSQL; nunca se devuelve un resultado vacío como si la consulta hubiera sido correcta.
- `UNAVAILABLE`: el cambio del reporte se guardó, pero el evento no pudo entregarse después de agotar los reintentos.

## Eventos hacia Tracking

Al completar un cambio administrativo de estado se publica un mensaje JSON con este esquema:

```json
{
  "eventId": "uuid",
  "reportId": "uuid",
  "domain": "example.com",
  "status": "Validated",
  "changedAt": "fecha-hora UTC ISO 8601",
  "evidenceReferences": ["referencia"]
}
```

La publicación persistente usa el exchange topic durable `tracking.events`, la cola durable `tracking.reports` y la clave `reports.changed`. Se requiere confirmación del broker antes de considerar entregado el evento. Ante errores de conexión, transporte o timeout se realizan hasta tres intentos por defecto; un timeout puede tener resultado ambiguo, por lo que los consumidores deben deduplicar usando `eventId`. Si todos fallan, el RPC responde `UNAVAILABLE`; el cambio ya persistido no se revierte. Este servicio no publica notificaciones.

Variables opcionales para la API: `RABBITMQ_PORT` (5672), `RABBITMQ_EXCHANGE` (`tracking.events`), `RABBITMQ_QUEUE` (`tracking.reports`), `RABBITMQ_ROUTING_KEY` (`reports.changed`), `RABBITMQ_MAX_ATTEMPTS` (3), `RABBITMQ_TIMEOUT_SECONDS` (5) y `RABBITMQ_RETRY_DELAY_MS` (200). Se pueden configurar en el entorno o en User Secrets; nunca se deben versionar credenciales.

## Seguridad

- No se incluyen contraseñas, tokens ni URIs reales en el repositorio.
- La configuración sensible se resuelve desde variables de entorno del sistema.
- El entorno de desarrollo apunta al contenedor PostgreSQL local por medio de la cadena de conexión del servicio.
