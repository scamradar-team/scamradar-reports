# Migraciones PostgreSQL

Esta carpeta contiene cambios versionados y modelos congelados de EF Core para el esquema privado de Reports.

- `20261112225225_InitialReportsSchema.cs` crea la tabla inicial y el índice por dominio; su `.Designer.cs` aporta metadatos de diseño.
- `20261122000000_AddEvidenceReferences.cs` agrega referencias de evidencia; su `.Designer.cs` refleja el modelo generado de esa revisión.
- `20261126000000_ReportWorkflow.cs` agrega propietario nullable, descripción y versión; crea historial y outbox, migra revisiones previas elegibles e indexa consultas y unicidad.
- `ReportWorkflowSnapshot.cs` define el modelo objetivo congelado para la migración de flujo.
- `ReportsDbContextModelSnapshot.cs` representa el modelo actual para futuras comparaciones de migración.

Las migraciones se aplican con EF Core desde el host o `DatabaseMigrationRunner`. La reversión de SR-T010 elimina tablas y columnas nuevas, por lo que debe evaluarse la conservación de datos antes de ejecutarla. Esquema y datos históricos en [../../docs/database.md](../../docs/database.md).
