# Base de datos de Reports

## Aislamiento y propiedad

`reports` es una base PostgreSQL privada del servicio Reports, alojada por `postgres-reports`. Reports administra `reports`, `report_reviews` y `report_outbox`; EF Core mantiene `__EFMigrationsHistory` en esa misma base. La base, las tablas y su historial de migraciones no se comparten con `analysis` ni `tracking`; los eventos enviados a Tracking no conceden acceso a sus tablas.

El StatefulSet `postgres-reports` usa el PVC `postgres-reports-data`. No elimine ese PVC al reiniciar pods si desea conservar los datos.

## Configuración requerida

El Job `reports-migrate` y PostgreSQL reciben configuración sin valores versionados:

| Variable | Origen | Uso |
| --- | --- | --- |
| `POSTGRES_HOST` | ConfigMap `scamradar-reports-config` | Host del servicio PostgreSQL |
| `POSTGRES_PORT` | ConfigMap `scamradar-reports-config` | Puerto, normalmente `5432` |
| `POSTGRES_DB` | Secret externo `scamradar-reports-secrets` | Base privada de Reports |
| `POSTGRES_USER` | Secret externo `scamradar-reports-secrets` | Usuario PostgreSQL |
| `POSTGRES_PASSWORD` | Secret externo `scamradar-reports-secrets` | Credencial PostgreSQL |

El servicio también acepta `ConnectionStrings__ReportsDb` o `DATABASE_URL` como cadena completa. Si se usa una de esas opciones, debe inyectarse desde un Secret externo; tiene precedencia sobre las variables `POSTGRES_*`. Se rechazan valores vacíos y placeholders. No incluya credenciales en Git, imágenes, argumentos de línea de comandos ni logs.

## Esquema del flujo SR-T010

La migración `20261126000000_ReportWorkflow` mantiene la tabla `reports` y agrega `owner_id` nullable, `description` y `version` con valor inicial 1. Crea `report_reviews` para registrar la decisión, motivo, revisor autenticado, fecha y versión previa; la relación restringe el borrado de reportes con historial. Crea `report_outbox` para persistir el evento de validación con su correlación, fecha, número de intentos y fechas de publicación/próximo intento. Ambas tablas tienen una fila como máximo por reporte mediante índices únicos.

Los registros legacy no reciben propietario; su nueva descripción queda vacía. Los que ya estaban revisados generan historial cuando tienen estado, motivo y fecha coherentes y quedan en versión 2. La migración no crea outbox para reportes validados históricos.

La transición de estado y la inserción en outbox se guardan mediante el mismo `SaveChanges` de EF Core. `reports.version` actúa como token de concurrencia optimista. La entrega RabbitMQ ocurre después del commit y se recupera consultando la outbox; cinco intentos fallidos dejan la fila para gestión manual, sin reintento automático ilimitado. El contrato operativo está en [report-workflow.md](report-workflow.md).

## Ejecutar migraciones

Para un despliegue Kubernetes desde una base recién provisionada:

1. Cree el Secret externo y el ConfigMap con las claves requeridas y aplique `../scamradar-bff/deploy/postgres/postgres-reports.yaml`.
2. Construya la imagen habitual del servicio:

   ```bash
   docker build -t scamradar-reports:latest .
   ```

3. En kind, la guía `../scamradar-bff/deploy/kind/README.md` construye y carga la imagen versionada. El Job común `../scamradar-bff/deploy/migrations/reports-migrate.yaml` utiliza esa misma imagen con `--migrate-only`; no necesita un bundle ni un Dockerfile migrador separado.
4. Compruebe que el Job termina con condición `Complete` y que existen las tablas de reportes, revisión, outbox y `__EFMigrationsHistory` antes de iniciar el Deployment. Mantenga el mismo Secret del servicio y de su PostgreSQL.

La imagen de servicio permite el modo dedicado equivalente con `dotnet ScamRadar.Reports.Api.dll --migrate-only`. Este modo valida la conexión y espera hasta 10 intentos, con 2 segundos entre ellos, antes de aplicar las migraciones pendientes. EF Core registra cada migración aplicada, por lo que repetir la ejecución es idempotente.

## Comprobar persistencia tras reiniciar PostgreSQL

Guarde el resultado de esta consulta antes del reinicio:

```bash
kubectl exec -n scamradar postgres-reports-0 -- sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -c "SELECT id, domain FROM reports ORDER BY created_at DESC LIMIT 5;"'
```

Reinicie solo el pod, sin borrar el PVC, y espere a que vuelva a estar listo:

```bash
kubectl delete pod postgres-reports-0 -n scamradar
kubectl wait --for=condition=Ready pod/postgres-reports-0 -n scamradar --timeout=180s
```

Repita la consulta anterior y compare los identificadores y dominios. La presencia de las mismas filas tras el reinicio confirma que PostgreSQL volvió a montar el PVC persistente.

La comprobación del entorno integrado y sus resultados están en
[regression-sr-t022.md](regression-sr-t022.md).
