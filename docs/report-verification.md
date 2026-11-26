# Verificación de reportes y moderación

Comprobación local del 26 de noviembre de 2026, sobre la rama `fix/sr-t010-report-workflow`
partiendo de `main` en `44c31c4`.

## Ejecución

```bash
docker build -f Dockerfile.test -t scamradar-sr010-unit .
docker compose --env-file "$TEST_ENV_FILE" -p scamradar-reports-verification \
  -f compose.test.yaml up --build --abort-on-container-exit --exit-code-from integration-tests
docker compose --env-file "$TEST_ENV_FILE" -p scamradar-reports-verification \
  -f compose.test.yaml down --volumes
```

`TEST_ENV_FILE` debe apuntar a un archivo privado externo con permisos `0600` y valores temporales
independientes para `TEST_DATABASE_PASSWORD`, `RABBITMQ_USER`, `RABBITMQ_PASSWORD` y
`REPORTS_INTERNAL_TOKEN`. El último debe tener al menos 24 caracteres. No imprimir ese archivo
ni publicar la configuración Compose resuelta.

## Resultados

La suite .NET aprobó 62 pruebas sin omisiones, con 69,06 % de cobertura de líneas. Comprueba identidad interna, propietario,
validaciones, IDNA, estados, motivo, repetición, recuperación de eventos y el snapshot PostgreSQL.
La cobertura incluye las migraciones propias, el snapshot y la composición del host; solo excluye archivos generados y auxiliares de compilación.

La suite de integración aprobó 13 pruebas con la imagen de producción y servicios reales:

- Alta y recuperación gRPC, con rechazo de lectura por otro usuario.
- Metadata ausente/inválida y acceso administrativo denegado al usuario común.
- Persistencia de autor, motivo, estado, versión e historial en PostgreSQL.
- Migraciones aplicadas dos veces y antecedentes pendientes separados de validados.
- Mensaje `ReportValidated` confirmado en RabbitMQ con sobre v1 y datos mínimos.
- Revisión repetida sin cambiar fecha/versión ni agregar eventos; descarte sin evento.
- Dos decisiones concurrentes: una confirma y otra recibe `ABORTED`.
- Dos revisiones idénticas concurrentes: ambas recuperan el mismo resultado, con un historial y un evento.

Las pruebas reales detectaron y permitieron corregir el conflicto de unicidad concurrente y la
precisión temporal de PostgreSQL: las fechas nuevas se generan con precisión de microsegundos
antes de guardar y responder. No se redujeron las aserciones de igualdad de las fechas.

Los dobles de las pruebas .NET no sustituyen a PostgreSQL ni RabbitMQ en la integración.
Estas pruebas verifican la producción de eventos del servicio, no la creación de notificaciones
por otro consumidor ni un despliegue externo. La red de pruebas no publica puertos.
