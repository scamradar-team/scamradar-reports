# Validación y normalización

Esta carpeta reúne reglas de entrada compartidas por los servicios gRPC.

- `DomainNormalizer.cs`: `NormalizeDomain(string)` convierte nombres IDN a ASCII, elimina espacios/punto final y pasa a minúsculas; devuelve cadena vacía si IDN falla. `IsDomainValid(string)` comprueba longitud total, etiquetas, guiones y caracteres permitidos; devuelve `bool`.
- `ReportRequestValidator.cs`: `ValidateDomain(string)` rechaza entrada vacía mediante `ArgumentException`; `ValidateAdministrativeStatus(ReportReviewStatus)` permite solo `Validated` o `Discarded` y en otro caso lanza `ArgumentOutOfRangeException`.

`ReportsService` y `ReportWorkflow` convierten o manejan estas reglas como errores gRPC. La identidad y permisos viven en `../Security/`, separados de la validación de contenido.
