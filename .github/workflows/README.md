# Workflow de calidad

`ci.yml` se ejecuta ante push o PR a main, en ubuntu-24.04 y con plazo de veinte
minutos. Requiere solo contents: read; no publica imágenes ni aplica despliegues.

1. Dockerfile.test restaura, compila y ejecuta xUnit/Coverlet con umbral global 60 %.
2. Dockerfile construye la imagen final no-root de ASP.NET Core.
3. Genera credenciales aleatorias en un archivo temporal 0600 fuera del checkout.
4. compose.test.yaml arranca la imagen con PostgreSQL y RabbitMQ, aplica migraciones
   y ejecuta los contratos reales por gRPC. El código de integration-tests se propaga.
5. always() elimina contenedores y volúmenes; un trap retira las credenciales incluso
   si falla la retirada Docker. No utiliza secretos ni bases del entorno de trabajo.

Los fallos de build, test, cobertura o integración detienen el job. La guía
[quality.md](../../docs/quality.md) reproduce los comandos y controles negativos.
