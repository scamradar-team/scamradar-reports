# Calidad, imágenes y automatización

El pipeline y los comandos locales usan la misma compilación y suite Docker.
Dockerfile y Dockerfile.test fijan SDK 8.0.428; la imagen final usa ASP.NET 8.0.34.
Los paquetes NuGet tienen versiones explícitas en los csproj. Dockerfile.integration
fija Python 3.12 por digest y compose.test.yaml fija digests de PostgreSQL 16 y
RabbitMQ 3. Al cambiar estas versiones repetir todas las comprobaciones siguientes.
La suite xUnit contiene dobles en memoria; la integración utiliza infraestructura real.

## Ejecución equivalente a CI

Desde la raíz:

```sh
docker build -f Dockerfile.test --target validation \
  --build-arg COVERAGE_THRESHOLD=60 -t scamradar-reports:validation .
docker build -t scamradar-reports:ci .
docker compose --env-file "$CI_ENV_FILE" -p reports-ci-local -f compose.test.yaml \
  up --build --abort-on-container-exit --exit-code-from integration-tests
docker compose --env-file "$CI_ENV_FILE" -p reports-ci-local -f compose.test.yaml \
  down --volumes
```

CI_ENV_FILE debe apuntar a un archivo privado externo con TEST_DATABASE_PASSWORD,
RABBITMQ_USER, RABBITMQ_PASSWORD y REPORTS_INTERNAL_TOKEN. Usar claves temporales,
independientes y aleatorias; no imprimirlas ni apuntar a bases existentes. La red
es interna y no publica puertos; PostgreSQL usa tmpfs. Eliminar el archivo al salir.
La integración aplica migraciones dos veces para comprobar reaplicación y después
consulta la imagen real por gRPC. Comprueba permisos, revisión, estados, concurrencia,
contratos y confirmación de eventos; los casos se describen en tests/integration.

## Bloqueo ante fallos

Dockerfile.test propaga el resultado de dotnet build/test y exige 60 % de líneas.
La cobertura incluye lógica propia y migraciones; las exclusiones de código generado
están justificadas en el csproj. Comprobar un umbral deliberadamente inalcanzable:

```sh
docker build -f Dockerfile.test --target validation \
  --build-arg COVERAGE_THRESHOLD=100 -t scamradar-reports:coverage-negative .
```

Se espera código no cero. Para comprobar fallo de prueba sin modificar el repositorio,
montar en la imagen validation un archivo xUnit temporal con una aserción fallida
dentro de /src/ScamRadar.Reports.Tests y ejecutar dotnet test con --no-restore,
configuración Release y las propiedades Coverlet de Dockerfile.test. La red puede
permanecer deshabilitada; retirar el contenedor y el archivo después. No sustituir
pruebas de negocio para conseguir una ejecución aprobada.

## Documentación y configuración externa

architecture.md conecta los módulos; los README de Services, Models, Data, Security,
Validators, Protos y Migrations describen sus archivos y métodos. database.md explica
el esquema y la reversión de migraciones. Los manifiestos de aplicación se entregan
en scamradar-bff/deploy/reports (Deployment/Service/ConfigMap/probes), con secretos
externos y sin cambios a las bases o infraestructura comunes.

## Resultado local — 28/11/2026

La ejecución equivalente al pipeline aprobó compilación y 62 pruebas xUnit, con
69,06 % de cobertura de líneas. La imagen final arrancó con PostgreSQL y RabbitMQ
reales; las 13 pruebas de integración aprobaron, incluida la reaplicación de
migraciones y los RPC autorizados. Exigir 100 % de cobertura hizo fallar el build
con código 1. Una aserción xUnit temporal, montada fuera del repositorio, produjo
un fallo y código 1 mientras las 62 pruebas originales seguían aprobando.
Se retiraron los contenedores, volúmenes y credenciales temporales de la comprobación.
Esta evidencia corresponde a la ejecución local equivalente; no afirma una ejecución
alojada de GitHub Actions antes de publicar la rama.
