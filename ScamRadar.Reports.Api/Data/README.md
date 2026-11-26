# Persistencia y mapeo EF Core

Esta carpeta conecta los modelos de `../Models/` con el esquema PostgreSQL privado del servicio.

- `ReportsDbContext.cs`: expone `Reports`, `ReportReviews` y `ReportOutbox`; `OnModelCreating(ModelBuilder)` aplica `ReportWorkflowMapping.Configure` y define columnas legacy de `reports`.
- `ReportWorkflowMapping.cs`: `Configure(ModelBuilder)` mapea propietario, descripción, versión concurrente, historial, outbox, índices y relaciones. No devuelve datos; configura el modelo que EF Core usa en consultas, guardados y migraciones.

`ReportsDbContext` recibe `DbContextOptions<ReportsDbContext>` desde `Program.cs`; Npgsql es el proveedor. La migración del esquema y la atomicidad de revisión/outbox se describen en [../../docs/report-workflow.md](../../docs/report-workflow.md) y [../../docs/database.md](../../docs/database.md).
