# ScamRadar.Reports.Api

Proyecto ASP.NET Core .NET 8 que publica los servicios gRPC legacy y `scamradar.reports.v1`, aplica migraciones PostgreSQL y ejecuta la recuperación periódica de la outbox.

- `Program.cs`: composición del host y registro de dependencias; en modo `--migrate-only` aplica migraciones.
- `ScamRadar.Reports.Api.csproj`: framework, dependencias NuGet y generación de servicios gRPC desde los dos `.proto`.
- `appsettings*.json`: ajustes no secretos específicos del entorno; los secretos se inyectan externamente.
- `Properties/launchSettings.json`: perfiles locales de ejecución.
- `Data/`, `Models/`, `Security/`, `Services/`, `Validators/`, `Protos/` y `Migrations/` contienen las capas descritas en sus README locales.

El contrato de flujo, metadata requerida y permisos está en [../docs/report-workflow.md](../docs/report-workflow.md). El servicio antiguo `reports` conserva consultas por dominio que no exigen identidad y no exponen el propietario ni la descripción añadida.
