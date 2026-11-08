# ScamRadar Reports

ScamRadar Reports es un microservicio de C# construido con ASP.NET Core, gRPC, Entity Framework Core y PostgreSQL. Su responsabilidad principal es gestionar reportes de dominios, consultar antecedentes por dominio normalizado y soportar la revisión administrativa del equipo.

## Propósito

- Registrar reportes de actividad sospechosa por dominio.
- Normalizar y consultar dominios antes de comparar antecedentes.
- Recuperar detalles y historial de un reporte para análisis interno.
- Permitir la revisión administrativa con estados: pendiente, validado y descartado.

## Estructura del proyecto

- `ScamRadar.Reports.Api/Protos/reports.proto`: contrato gRPC del servicio `Reports`.
- `ScamRadar.Reports.Api/Services/ReportsService.cs`: implementación del servicio.
- `ScamRadar.Reports.Api/Models/`: modelos de conexión, estado de revisión y configuración.
- `ScamRadar.Reports.Api/Validators/`: validación y normalización de dominios.
- `ScamRadar.Reports.Tests/`: pruebas de configuración y validación del contrato.

## Requisitos locales

- .NET SDK 8.0+
- Docker Desktop con Docker Compose disponible

## Levantar PostgreSQL con Docker Compose

Desde la raíz del repositorio:

```bash
docker compose up -d postgres
```

El servicio expone la base de datos en `localhost:5432` y usa variables de entorno seguras como `POSTGRES_DB`, `POSTGRES_USER` y `POSTGRES_PASSWORD`. No se almacenan valores reales en el código fuente.

## Ejecutar la API

```bash
dotnet restore

dotnet build

dotnet run --project ScamRadar.Reports.Api/ScamRadar.Reports.Api.csproj
```

## Ejecutar pruebas

```bash
dotnet test ScamRadar.Reports.sln --collect:"XPlat Code Coverage"
```

## Seguridad

- No se incluyen contraseñas, tokens ni URIs reales en el repositorio.
- La configuración sensible se resuelve desde variables de entorno del sistema.
- El entorno de desarrollo apunta al contenedor PostgreSQL local por medio de la cadena de conexión del servicio.
