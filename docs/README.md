# Documentación

Esta carpeta explica la arquitectura, persistencia y contratos operativos de ScamRadar Reports.

- `architecture.md`: componentes, límites entre servicios gRPC y ejecución general.
- `database.md`: propiedad de la base PostgreSQL, configuración, migraciones y persistencia.
- `report-workflow.md`: contrato SR-T010, metadata de identidad, permisos, idempotencia, outbox y límites de reintento.
- `report-verification.md`: comandos y resultados de compilación, cobertura e integración de SR-T010.
- `regression-sr-t022.md`: cierre de regresión, validación de CI, cobertura y contratos de SR-T022.

La documentación enlaza a los contratos y componentes de `ScamRadar.Reports.Api`; no sustituye esos archivos como fuente de implementación. No declara aprobadas pruebas no ejecutadas.
