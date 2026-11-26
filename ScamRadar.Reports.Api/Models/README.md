# Modelos

Esta carpeta contiene entidades EF Core, estados y opciones de conexión usadas por servicios y persistencia.

- `Report.cs`: entidad `Report`; reúne dominio, URL y vendedor legacy, referencias de evidencia, propietario opcional, descripción, versión, estado, datos de revisión e historial. Sus propiedades son persistidas y las consultas nuevas las proyectan al contrato v1.
- `ReportReview.cs`: entidad de auditoría con reporte, revisor opcional para compatibilidad histórica, decisión, motivo, fecha y versión anterior.
- `ReportOutboxEvent.cs`: estado durable de entrega: `EventId`, reporte, dominio, correlación, fecha de ocurrencia/publicación, siguiente intento y contador.
- `ReportReviewStatus.cs`: enumeración compartida de estado; `Unspecified`, `Pending`, `Validated` y `Discarded` se convierten a texto en PostgreSQL.
- `ReportChangedEvent.cs`: registro interno que transporta datos al publicador; no es el JSON final por sí mismo.
- `DatabaseSettings.cs`: resuelve la configuración de conexión para inicializar el proveedor en el host.

`ReportsDbContext` y los mapeos de estas entidades están en `../Data/`. El formato de evento y las reglas de legado están en [../../docs/report-workflow.md](../../docs/report-workflow.md).
