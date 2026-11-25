# Arquitectura de ScamRadar Reports

## Módulos

- `Program.cs`: configura ASP.NET Core, gRPC, PostgreSQL, validadores y publicación de eventos.
- `Protos/reports.proto`: contrato protobuf del servicio gRPC `Reports`.
- `Services/ReportsService.cs`: lógica de consulta y revisión de reportes.
- `Validators/`: validación de solicitudes y normalización de dominios.
- `Data/ReportsDbContext.cs` y `Models/`: persistencia EF Core, entidades y opciones de base de datos.
- `Services/ReportEventPublisher.cs`: serializa cambios y reintenta su publicación; `RabbitMqConfirmedMessageTransport` declara recursos durables y espera confirmación del broker.
- `ScamRadar.Reports.Tests/`: pruebas xUnit de contrato, validación, servicio y entrega de eventos.

## Servicio gRPC y métodos principales

El servicio `Reports` ofrece:

- `NormalizeDomain`: normaliza el dominio (espacios, punto final y minúsculas) y valida su formato.
- `GetReportDetail`: obtiene el detalle por identificador y dominio normalizado.
- `ListReportHistory`: devuelve páginas de reportes pendientes y validados, sus recuentos y el token de continuación.
- `ReviewAdministrative`: valida y persiste el cambio de estado pendiente a validado o descartado; publica el evento confirmado hacia Tracking.

`DomainNormalizer` implementa `NormalizeDomain` e `IsDomainValid`; `ReportRequestValidator` valida dominios y estados administrativos. Los errores RPC distinguen argumentos inválidos, registros inexistentes, fallos internos de base de datos y fallos de entrega del evento.

## Migraciones EF Core

Las migraciones están en `ScamRadar.Reports.Api/Migrations/`:

- `20261112225225_InitialReportsSchema`: crea `reports` y el índice `ix_reports_domain`.
- `20261122000000_AddEvidenceReferences`: agrega `evidence_references` como `text[]` no nulo; las filas existentes reciben un arreglo vacío.

Configure PostgreSQL mediante variables externas (`POSTGRES_HOST`, `POSTGRES_PORT`, `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD`). Instale la herramienta EF Core si aún no está disponible y aplique las migraciones desde la raíz:

```bash
dotnet tool install --global dotnet-ef --version 8.0.8
dotnet ef database update --project ScamRadar.Reports.Api/ScamRadar.Reports.Api.csproj
```

La reversión se realiza con `dotnet ef database update <migración-anterior>`; no elimine la base de datos para revertir cambios.

## Pruebas y cobertura

Desde la raíz, restaure dependencias y ejecute las pruebas con Coverlet. El umbral agregado de líneas es 60 % y hace fallar el comando si no se alcanza:

```bash
dotnet restore ScamRadar.Reports.sln
dotnet test ScamRadar.Reports.sln --configuration Release /p:CollectCoverage=true /p:CoverletOutputFormat=cobertura /p:Threshold=60 /p:ThresholdType=line /p:ThresholdStat=total
```

La cobertura excluye el código protobuf generado y los archivos de migraciones EF Core; así mide el código mantenido de la aplicación.

## Imagen Docker

El `Dockerfile` publica la API .NET 8 en una imagen runtime .NET 8, como usuario no-root, en el puerto 8080. No incluye credenciales: suministre `POSTGRES_PASSWORD` desde el entorno y configure la conexión al servicio PostgreSQL correspondiente.

```bash
docker build -t scamradar-reports:local .
: "${POSTGRES_PASSWORD:?Configure POSTGRES_PASSWORD en el entorno}"
docker run --rm --publish 8080:8080 --env POSTGRES_PASSWORD scamradar-reports:local
```

La API requiere contraseña de PostgreSQL incluso antes de aceptar solicitudes. El comando anterior deja la aplicación en primer plano; deténgala con `Ctrl+C` y Docker eliminará el contenedor temporal. En Compose, use el servicio `postgres` como `POSTGRES_HOST`; fuera de esa red indique el host accesible desde el contenedor.
