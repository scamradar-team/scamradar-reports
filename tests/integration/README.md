# Pruebas de integración

Esta carpeta prueba el flujo de reportes contra la API gRPC, PostgreSQL y RabbitMQ reales en una red Docker privada. El módulo support comparte clientes, identidades y acceso SQL; los módulos test cubren acceso, validación, persistencia, moderación y eventos. run.sh genera los stubs Python temporales desde los protos de la API y ejecuta pytest; requirements.txt fija sus dependencias.

Desde la raíz, configure TEST_DATABASE_PASSWORD, RABBITMQ_USER, RABBITMQ_PASSWORD y REPORTS_INTERNAL_TOKEN en el entorno. Use valores de prueba locales, sin guardarlos en archivos versionados. El token interno debe tener al menos 24 caracteres. Ejecute docker compose --env-file <archivo-local> -f compose.test.yaml up --build --abort-on-container-exit --exit-code-from integration-tests. No publica puertos y elimina datos al retirar los contenedores. reports aplica --migrate-only dos veces antes de iniciar la API para comprobar idempotencia de las migraciones.

La suite no acredita despliegues externos. Para obtener detalles de fallas, conserve la salida de Compose; no incluya credenciales en registros compartidos.

## Archivos y conexiones

- `support.py`: `identity(role, subject)` construye identidades de prueba;
  `metadata(caller, token)` genera cabeceras internas. `BoundedStub` limita cada RPC a 20 segundos.
  Las fixtures `channel` y `read_stub` abren gRPC real; `callers` proporciona identidades distintas
  y `report_factory` crea registros por RPC. `event_queue` declara una cola de prueba y la elimina
  al terminar. `database_connection` y `rabbit_connection` abren conexiones reales;
  `receive_event(queue, timeout)` espera un evento con límite y devuelve JSON o `None`.
  `new_review` envía una revisión y `rpc_code(call)` verifica su error público.
- `conftest.py`: registra las fixtures compartidas para pytest.
- `test_access.py`: creación, propietario, consulta administrativa y credenciales inválidas.
- `test_review.py`: permisos, decisiones inválidas, persistencia SQL, migración y estados separados.
- `test_events.py`: sobre interoperable, repetición de revisión y ausencia de evento al descartar.
- `test_concurrency.py`: decisiones concurrentes distintas y revisiones idénticas simultáneas;
  exige una sola transición, historial y evento, con fechas y versión estables.
- `run.sh`: genera enlaces protobuf en `/tmp` y ejecuta pytest; `requirements.txt` fija dependencias.

`Dockerfile.integration` construye el ejecutor y su archivo `.dockerignore` excluye credenciales
y artefactos. `compose.test.yaml` conecta API, broker y base desechables sin puertos públicos.
Para retirar el entorno, repetir el comando Compose sustituyendo `up ...` por `down --volumes`.
