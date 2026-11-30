# Cierre de Regresión y Pipelines — SR-T022 (`scamradar-reports`)

## 1. Validación de Pipeline CI
- Se verificó `.github/workflows/ci.yml` con `CI_ENV_FILE` definido en el paso de inicialización mediante `$GITHUB_ENV` (`echo "CI_ENV_FILE=$RUNNER_TEMP/reports-ci.env" >> "$GITHUB_ENV"`), sin referencias inválidas en el bloque `env` del job.
- El stage `validation` de `Dockerfile.test` exige `COVERAGE_THRESHOLD=60` antes de construir la imagen de producción y ejecutar las pruebas de integración de `compose.test.yaml`.

## 2. Regresión de Contratos, Permisos y Estados
- **Suite unitaria y de contratos (.NET 8 / xUnit):** 62 pruebas aprobadas, 0 fallidas y 0 omitidas (`69,06 %` de cobertura de líneas, `77,18 %` de ramas y `87,02 %` de métodos).
- **Contratos gRPC:** Se verificó la compatibilidad de consultas legacy en `reports.proto` (`NormalizeDomain`, `GetReportDetail`, `ListReportHistory`) y los flujos autenticados de `report_workflow.proto` (`CreateReport`, `GetReport`, `ListPendingReports`, `ReviewReport`).
- **Permisos y estados:** Validada la autenticación por metadata interna (`ReportsIdentity`), el aislamiento de lectura por propietario/administrador, la transición controlada desde `PENDING` hacia `VALIDATED` o `DISCARDED` y la idempotencia/concurrencia ante revisiones simultáneas (`ABORTED`).

## 3. Persistencia, Manejo de Errores y Estado Integrado
- **Persistencia y migraciones:** Esquema gestionado con Entity Framework Core sobre instancia privada PostgreSQL (`docs/database.md`), incluyendo `evidence_references` y tablas de revisión y outbox.
- **Manejo de errores y outbox:** Al validar un reporte se persiste el evento `ReportValidated` (`report.validated.v1` en el exchange `scamradar.events`) dentro de la misma transacción; `ReportOutboxDispatcher` y `ReportOutboxWorker` aplican reintentos acotados (hasta 5 intentos) y devuelven errores gRPC explícitos (`INVALID_ARGUMENT`, `NOT_FOUND`, `PERMISSION_DENIED`, `ABORTED`, `UNAVAILABLE`, `INTERNAL`).
- **Pendientes en entorno integrado:** Validar el flujo completo extremo a extremo junto a `bff`, `analysis` y `tracking` una vez desplegados los manifiestos comunes en el clúster.
