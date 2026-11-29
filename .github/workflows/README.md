# Workflow de calidad

`ci.yml` se ejecuta ante push o PR a main, en ubuntu-24.04 y con plazo de veinte
minutos. Requiere solo contents: read; no publica imágenes ni aplica despliegues.

La ruta del archivo privado se calcula en un paso de shell desde RUNNER_TEMP y se
comparte mediante GITHUB_ENV; las claves no se escriben en GITHUB_ENV. La limpieza
resuelve la misma ruta aunque falle un paso anterior a su configuración. Validar
ci.yml con actionlint permite detectar contextos no admitidos de GitHub Actions,
como runner.temp dentro del env del job, además de errores de sintaxis YAML.

1. Dockerfile.test restaura, compila y ejecuta xUnit/Coverlet con umbral global 60 %.
2. Dockerfile construye la imagen final no-root de ASP.NET Core.
3. Genera credenciales aleatorias en un archivo temporal 0600 fuera del checkout.
4. compose.test.yaml arranca la imagen con PostgreSQL y RabbitMQ, aplica migraciones
   y ejecuta los contratos reales por gRPC. El código de integration-tests se propaga.
5. always() elimina contenedores y volúmenes; un trap retira las credenciales incluso
   si falla la retirada Docker. No utiliza secretos ni bases del entorno de trabajo.

Los fallos de build, test, cobertura o integración detienen el job. La guía
[quality.md](../../docs/quality.md) reproduce los comandos y controles negativos.

## Verificación de la corrección — 29/11/2026

Desde la raíz del repositorio:

```sh
docker run --rm -v "$PWD:/repo:ro" -w /repo rhysd/actionlint:latest .github/workflows/ci.yml
```

Actionlint rechazó el workflow anterior por el contexto runner en env del job y
aprobó el corregido. Se ejecutaron los bloques reales de configuración/generación
con un RUNNER_TEMP externo, incluidos espacios en la ruta: GITHUB_ENV compartió solo
la ruta y las claves quedaron con permisos 0600. Docker Compose validó la configuración
con esas variables. Las comprobaciones de limpieza usaron un doble del comando Docker
para evitar retirar servicios ajenos: tanto el éxito como un fallo de Docker y la
ausencia de configuración previa eliminaron las credenciales cuando correspondía.
No se modificaron suites, umbrales, contratos ni lógica del servicio.
