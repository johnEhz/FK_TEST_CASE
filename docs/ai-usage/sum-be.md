# SUM-BE: POST selection-summary y shortfall (ADR-028)

- **Herramienta y modelo:** Kiro Crew, agente pp-backend-engineer, modelo Auto (selección dinámica del servidor).
- **Prompt recibido (anonimizado):** implementar ADR-028 en la rama `feature/backend-sum`: cambiar `GET /invoices/selection-summary?ids=` por `POST` con `{"invoiceIds":[...]}` (1 a 50 únicos, propiedades extra 400, ajeno = inexistente 404, sin `Idempotency-Key`); añadir `shortfall` y `sufficient` a `creditImpact` y a cada proyección, con `availableAfter` nunca negativo; RN-12 sin cambios; ajustar pruebas.
- **Objetivo:** que el modal de simular muestre cuánto falta, calculado por el servidor desde la base, con `decimal`.
- **Resultado:** POST en `InvoicesController`, `InvoiceSelectionRequest` con `[Required]` (propiedades extra rechazadas por `UnmappedMemberHandling.Disallow`), exclusión de la ruta en `IdempotencyMiddleware`, `Cache-Control: no-store`, GET eliminado. `CreditImpactService` calcula `Shortfall = max(0, toReserve - disponible)` por proyección y el mayor en `creditImpact`. El campo de error pasó de `ids` a `invoiceIds`.
- **Verificación:** `dotnet build backend/ProntoPago.sln`: 0 advertencias. Unitarias 163/163. Integración filtrada (InvoiceSelectionSummary, CreditImpact, ContractShape, Simulate, Idempotency): 63/63. No se ejecutó el resto de integración ni aceptación. `UxScenarioTests` de aceptación (QA) puede usar el GET; lo migra QA.
- **Decisión del candidato:**
