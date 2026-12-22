# AI usage: API-ENV-BE

- **Herramienta y modelo:** Kiro Crew, agente `pp-backend-engineer` (Ruta C), modelo seleccionado dinámicamente por el servidor (Auto).
- **Prompt recibido (anonimizado):** implementar ADR-020 y `docs/api/openapi.yaml` @07308cf. Todo éxito con cuerpo devuelve `{ data, meta }`, listas paginadas con `PageMeta`, 204 sin cuerpo, errores sin envolver. Controladores que solo reciben, llaman a un servicio de aplicación y devuelven el sobre, sin lambdas, métodos privados ni objetos armados a mano. La idempotencia guarda el sobre completo. Actualizar pruebas de integración y agregar una que compare las rutas con `openapi.yaml`. No tocar las pruebas de aceptación.
- **Objetivo y contexto:** el contrato aprobado cambió (ADR-020). El backend debía emitirlo y los controladores debían quedar sin lógica.
- **Resultado:**
  - Tipos `ApiResponse<T>`, `PagedResponse<T>`, `ResponseMeta`, `PageMeta`, `InvoiceListMeta` con fábricas estáticas en `Api/Contracts/Common/`.
  - `ApiResult` (IActionResult) arma el sobre con el correlationId del contexto. `EnvelopeRenderer` produce el mismo cuerpo para la respuesta que guarda la clave de idempotencia (RN-18), dentro de la transacción de los efectos (A-01).
  - Puertos nuevos `ICorrelationContext` e `IStoredResponseRenderer`: los servicios ya no reciben `correlationId` ni la lambda `render`.
  - `DevHooksService` devuelve vistas (`ClockView`, ajuste de instantes); los mapeos a DTO pasaron a `DevDtoMapper`.
  - Se eliminaron `ApiResponder`, `ListResponse<T>`, `PagedResponse` anterior, `PagedResponseMapper` y `HttpContextExtensions`.
  - Prueba nueva `ContractShapeTests` con un validador mínimo de `openapi.yaml` (`OpenApiSpec`, paquete de pruebas YamlDotNet 18.1.2) que recorre las 17 operaciones documentadas.
- **Verificación:** `dotnet build backend/ProntoPago.sln` sin advertencias; `ProntoPago.UnitTests` 79/79; `ProntoPago.IntegrationTests` 115/115. `ProntoPago.AcceptanceTests` (de QA, sin tocar) falla 55 de 65 por el nuevo formato; QA la ajusta en API-ENV-QA.
- **Decisión del candidato:**