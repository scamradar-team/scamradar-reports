# ScamRadar.Reports.Tests

Proyecto xUnit para pruebas unitarias y de servicio del API. Usa .NET 8, EF Core InMemory y `Grpc.Core.Testing`; por tanto, una prueba con proveedor en memoria no demuestra bloqueo `FOR UPDATE`, migración PostgreSQL ni confirmación de RabbitMQ.

- `ReportsServiceTests.cs` y `ReportsServiceValidationTests.cs`: comportamiento de handlers legacy y validaciones.
- `ReportsServiceModerationTests.cs`: escenarios de moderación y autorización del flujo.
- `ReportEventPublisherTests.cs`: serialización/reintentos usando sustitutos de transporte.
- `ReportContractConfigurationTests.cs`: configuración/contratos del servicio.
- `DatabaseUrlConfigurationTests.cs`: resolución de configuración de base de datos.
- `WorkflowFixture.cs` y `TestCalls.cs`: configuración de servicios de prueba, metadata y llamadas gRPC.
- `RecordingReportEventPublisher.cs`: publicador de prueba que registra eventos enviados.
- `ReportWorkflowTests.cs`: alta, validaciones, IDNA, lectura privada y paginación administrativa.
- `ReportWorkflowReviewTests.cs`: transiciones, versiones obsoletas y repetición sin nuevos efectos.
- `ReportsIdentityTests.cs`: token interno, rol, identidad inválida y metadata duplicada.
- `ReportOutboxTests.cs`: entrega fallida, recuperación con el mismo identificador y límite de intentos.
- `ReportMigrationTests.cs`: compara el snapshot versionado con el modelo PostgreSQL actual sin abrir una conexión.
- `ScamRadar.Reports.Tests.csproj`: dependencias, exclusiones de cobertura y referencia al API.

`Dockerfile.test` define el target `validation`: restaura y compila la solución,
ejecuta todas las pruebas xUnit y exige el umbral de líneas recibido por
`COVERAGE_THRESHOLD` (60 por defecto). El workflow de CI usa ese mismo target y
construye después la imagen runtime y ejecuta la integración real. Los comandos están en el [README raíz](../README.md).
`compose.test.yaml` y `tests/integration/` cubren PostgreSQL y RabbitMQ reales; son
una medición separada de la cobertura unitaria y requieren las variables
temporales documentadas allí. La ejecución local de esta rama y los controles negativos se documentan en
[quality.md](../docs/quality.md). La evidencia anterior permanece en
[report-verification.md](../docs/report-verification.md).
