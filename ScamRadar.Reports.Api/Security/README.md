# Seguridad interna

Esta carpeta valida la frontera de servicio a servicio para los RPC del flujo nuevo y para la revisión legacy.

- `ReportsIdentity.cs`: contiene `ReportsSecurityOptions` (token interno), `CallerIdentity` (subject, rol y correlación) y `ReportsIdentity.Require(ServerCallContext, administrator)`. El método lee metadata, compara el secreto en tiempo constante, valida JSON/UUID/rol/correlación/versión y opcionalmente exige `ADMIN`; devuelve identidad o lanza `RpcException` (`UNAVAILABLE`, `UNAUTHENTICATED` o `PERMISSION_DENIED`).

`REPORTS_INTERNAL_TOKEN` se inyecta mediante configuración en `Program.cs`; la identidad la prepara el BFF a partir de la sesión autenticada. El campo de propietario no se acepta desde el request. Ver [../../docs/report-workflow.md](../../docs/report-workflow.md) para el formato de metadata y límites de confianza.
