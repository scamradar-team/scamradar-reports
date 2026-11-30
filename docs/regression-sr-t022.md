# Regresión final de reportes

Cierre comprobado el 30/11/2026 con Docker Linux arm64 y un clúster kind nuevo.
Se reutilizaron las suites, el umbral y el pipeline existentes; no se reconstruyó
el flujo de CI ni se amplió el comportamiento del servicio.

## Suite, cobertura y compilación

| Comprobación separada | Resultado |
| --- | --- |
| Compilación Release y xUnit | 62 pruebas aprobadas, ninguna omitida |
| Cobertura de líneas / ramas / métodos | 69,06 % / 77,18 % / 87,02 % |
| Umbral obligatorio | 60 % de líneas, mantenido |
| Imagen y pruebas gRPC con PostgreSQL/RabbitMQ reales | 13 pruebas aprobadas |

Se construyó la imagen de validación y se ejecutó de nuevo `dotnet test` dentro de
un contenedor sin red. La cobertura conserva lógica propia, migraciones y host;
las exclusiones de código generado se mantienen documentadas en la configuración.
El pipeline de la revisión base `c3f1b57` estaba aprobado. La integración aplicó las
tres migraciones EF Core dos veces antes de abrir el servicio.

## Entorno y contratos revisados

El despliegue integrado utilizó Reports `c3f1b57`, Analysis `bc29336`, BFF `4477bc2`,
Tracking `0f2226a`, Investigator `902feec` y Web `2dfb88f`. El lock externo conserva
las revisiones completas e identificadores de las imágenes construidas.

Se contrastaron `reports.proto` y `report_workflow.proto` con las copias del BFF.
El primero coincide byte a byte; en workflow solo cambia la ruta de importación
`Protos/reports.proto` por `reports.proto`, apropiada a la carpeta consumidora.
Paquete v1, servicios, mensajes, campos y numeración permanecen iguales. Los RPC
reales de la suite y del recorrido integrado verificaron compatibilidad, metadata
interna y respuestas; no se sustituyeron los servicios por simulaciones.

| Regresión | Evidencia |
| --- | --- |
| Privacidad | GetReport permite autor/ADMIN; otro usuario recibe NOT_FOUND. Token ausente/inválido produce UNAUTHENTICATED. Smoke GraphQL también comprueba lectura cruzada denegada. |
| Moderación | Usuario común sin permisos para cola/revisión; validación ADMIN con motivo obligatorio, estado y versión persistidos. |
| Estados | PENDING permanece separado de VALIDATED/DISCARDED; descartar no publica ReportValidated. |
| Idempotencia/concurrencia | Revisiones repetidas conservan fecha/versión; decisiones distintas concurrentes dejan una transición; idénticas producen un historial y un evento. |
| Broker | Sobre ReportValidated v1 confirmado en RabbitMQ, correlación y payload mínimos. En el recorrido integrado, Tracking crea el aviso y el usuario confirma su lectura. |
| Análisis/investigación | El reporte validado aparece en antecedentes y en la evidencia del informe consultado mediante el BFF. |

Las 13 pruebas `tests/integration` emplearon PostgreSQL y RabbitMQ reales en una
red Docker privada. Las dos pruebas Playwright existentes pasaron sobre el clúster
integrado; solo el proveedor externo del modelo fue simulado explícitamente.
REST, cliente/servidor MCP por HTTP, gRPC y persistencia fueron reales. El fallo
controlado del proveedor conservó el análisis y permitió reintentar el mismo trabajo.

## Persistencia, recuperación y correcciones documentales

Antes y después de reemplazar los Pods de las tres bases se compararon recuentos y
huellas del contenido completo de filas, sin actividad concurrente. Reports
conservó **2 reportes y 1 revisión**, con contenido idéntico; cada Pod cambió de UID
y retuvo el mismo PVC. Los historiales de migraciones y las tablas permanecieron.
La comprobación TCP verificó usuario/base propios y rechazó las contraseñas ajenas.
Las dos pruebas del recorrido integrado volvieron a aprobar tras recuperar las
bases. Los recuentos anteriores se tomaron antes de esa segunda ejecución.

La outbox es transaccional y sus pruebas cubren confirmación, reintentos e
idempotencia. Los errores gRPC de validación, identidad, recurso ajeno y concurrencia
se verificaron por separado; los conflictos de unicidad esperados en esas pruebas
no representan un fallo de la suite.

Se corrigió `database.md`, que aún instruía construir un bundle migrador retirado.
La guía ahora usa la imagen normal y el Job común con `--migrate-only`, igual al
entorno comprobado. La mejora previa de disponibilidad AMQP pasó la suite real.
No se detectaron regresiones críticas ni quedan pendientes propios de este cierre.

## Reproducción

Desde la raíz, preparar el archivo externo con credenciales temporales descrito en
[quality.md](quality.md), sin registrarlo en Git:

```sh
docker build -f Dockerfile.test --target validation \
  --build-arg COVERAGE_THRESHOLD=60 -t scamradar-reports:final-regression .
docker run --rm --network none scamradar-reports:final-regression \
  dotnet test ScamRadar.Reports.sln --configuration Release --no-build \
  /p:CollectCoverage=true /p:CoverletOutputFormat=cobertura \
  /p:Threshold=60 /p:ThresholdType=line /p:ThresholdStat=total
docker compose --env-file "$CI_ENV_FILE" -p reports-final-regression \
  -f compose.test.yaml up --build --abort-on-container-exit --exit-code-from integration-tests
docker compose --env-file "$CI_ENV_FILE" -p reports-final-regression \
  -f compose.test.yaml down --volumes
```

Desde BFF, reutilizar el perfil integrado:

```sh
STATE_DIR="$HOME/.local/state/scamradar-final-regression"
python3 deploy/e2e/run.py prepare --state "$STATE_DIR" --cluster scamradar-final-regression
python3 deploy/e2e/run.py run --state "$STATE_DIR"
python3 deploy/kind/manage.py databases --state "$STATE_DIR"
python3 deploy/e2e/run.py run --state "$STATE_DIR"
python3 deploy/e2e/run.py down --state "$STATE_DIR" --delete-data
```

Los requisitos están en `scamradar-bff/deploy/e2e/README.md`. Usar estado nuevo fuera
de Git y un clúster dedicado; el retiro elimina sus PVC locales. El resultado
`e2e-result.json` identifica proveedor simulado y servicios reales; `database-result.json`
registra cambio de Pods y conservación de PVC sin claves. Para comprobar las filas
de negocio, comparar recuentos y huellas de `reports`/`report_reviews` antes y después
del reinicio, sin publicar los datos. Esta evidencia corresponde al entorno local
integrado y no afirma un despliegue externo. La consulta comparada por tabla fue:

```sql
SELECT count(*),
       md5(COALESCE(string_agg(to_jsonb(t)::text, '' ORDER BY to_jsonb(t)::text), ''))
FROM reports AS t;
```
