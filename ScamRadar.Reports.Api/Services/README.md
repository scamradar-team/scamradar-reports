# Servicios

Esta carpeta implementa los RPC, la lógica de aplicación, consultas legacy y publicación durable de eventos.

- `ReportsService.cs` / `ReportsService.Queries.cs`: handlers legacy de revisión administrativa y consultas de dominio. Usan `ExecuteDatabaseCall` para mapear errores de base a gRPC; las lecturas antiguas no requieren identidad y no exponen propietario/descripción nueva.
- `ReportWorkflow.cs` / `ReportWorkflow.Review.cs`: creación, lectura privada, listado pendiente administrativo y transición de revisión. Devuelven modelos persistidos o errores gRPC; usan `ReportsIdentity`, `DomainNormalizer`, `ReportsDbContext` y `ReportOutboxDispatcher`.
- `ReportWorkflowService.cs`: adaptador gRPC del contrato v1; convierte mensajes protobuf a operaciones de workflow y modelos de vuelta a protobuf. `Execute` conserva errores RPC y oculta errores inesperados como `INTERNAL`.
- `ReportOutboxDispatcher.cs`: bloquea por reporte la fila en PostgreSQL, publica si es elegible y actualiza el resultado/fecha siguiente; devuelve si ya está entregada o se entregó en ese intento.
- `ReportOutboxWorker.cs`: `BackgroundService` que cada cinco segundos busca hasta 20 reportes elegibles y solicita al dispatcher entregarlos.
- `ReportEventPublisher.cs`: serializa el sobre `ReportValidated` versión 1 y reintenta el transporte hasta el máximo configurado; omite estados distintos de `Validated`.
- `RabbitMqConfirmedMessageTransport.cs`: publica JSON persistente, `mandatory` y con confirmación en exchange topic; devuelve tarea completada o lanza error de transporte.
- `ReportEventPublisherOptions.cs`: valores de host, credenciales, exchange, routing key, timeout y reintentos leídos desde configuración.
- `IReportEventPublisher.cs` / `IConfirmedMessageTransport.cs`: interfaces para separar serialización/publicación del transporte y permitir sustitutos de prueba.
- `ReportEventTransportException.cs`: excepción de transporte distinguible para reintentos.
- `DatabaseMigrationRunner.cs`: aplica migraciones al modo dedicado, valida conexión y reintenta conexión durante la ventana configurada.

La revisión y creación de outbox comparten `SaveChanges`; el envío de red ocurre después. Una fila agotada queda para gestión manual. Contrato detallado en [../../docs/report-workflow.md](../../docs/report-workflow.md).

## Operaciones de aplicación

`CreateAsync(domain, description, seller, context)` valida la entrada y devuelve el reporte persistido,
con propietario tomado de la identidad interna. `GetAsync(id, context)` devuelve un reporte autorizado
con revisiones o `NOT_FOUND`. `PendingAsync(size, offset, context)` devuelve hasta tamaño + 1 reportes
para construir la página administrativa. `ReviewAsync(id, decision, reason, expectedVersion, context, legacy)`
devuelve el reporte revisado o repetido, comprueba permisos y versión y coordina el envío de su evento.
La opción `legacy` se usa únicamente desde el RPC anterior, que no transporta versión.

`DeliverAsync(reportId, cancellationToken)` devuelve `true` si el evento ya está publicado o se confirmó
en ese intento; devuelve `false` si está pendiente, aplazado o agotado. El worker ejecuta esa operación
en un scope de base de datos y respeta la cancelación al apagar el proceso.
