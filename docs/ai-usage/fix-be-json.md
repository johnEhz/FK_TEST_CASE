# fix-be-json

- Herramienta y modelo: Kiro Crew, agente pp-backend-engineer (modelo seleccionado automáticamente).
- Seed (anonimizado): dos arreglos en `feature/backend-fix-json`: (1) respuestas JSON con caracteres UTF-8 reales
  en lugar de `\u00E1`, con `JavaScriptEncoder.Create(UnicodeRanges.All)` en todos los serializadores;
  (2) M-01, liberar el contenedor `postgres:16-alpine` de las pruebas.
- Resultado:
  - `Api/Http/ApiJson.cs`: un solo codificador y las opciones de error. `Program.cs` (AddJsonOptions) lo usa, por lo que
    `ApiResult`, `EnvelopeRenderer` y la respuesta guardada por RN-18 salen igual. `ErrorWriter` usa `ApiJson.ErrorOptions`.
  - `PostgresServer.cs` (integración y aceptación): `ProcessExit` libera el contenedor (xUnit 2 no tiene fixture de ensamblado). Ryuk sigue activo.
  - Pruebas nuevas en `TextAndScopeTests`: tilde literal y `<>&'` escapados; respuesta repetida por idempotencia idéntica byte a byte.
- Verificación: build sin advertencias; unitarias 79/79, integración 119/119, aceptación 63 pasan y 2 omitidas, una suite a la vez.
  Tras cada ejecución, 0 contenedores postgres con la etiqueta de Testcontainers.
