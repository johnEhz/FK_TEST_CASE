# Uso de IA: SUM-ARCH

- **Herramienta y modelo.** Kiro Crew, agente `pp-solution-architect`, modelo Auto (selección dinámica del servidor).
- **Prompt recibido (anonimizado).** Escribir ADR-028 que reemplaza parte de ADR-027: pasar `GET /invoices/selection-summary?ids=` a `POST` con cuerpo `{ "invoiceIds": [...] }` (1 a 50, únicos, solo lectura, sin `Idempotency-Key`, justificar frente a RN-18, eliminar o deprecar el GET). Agregar `sufficient` y `shortfall` a `creditImpact`, y decidir qué hacer con `availableAfter` negativo. Actualizar `openapi.yaml`, `errors.md` y `README.md` de `docs/api`.
- **Objetivo.** Sacar los ids de la URL y que el servidor, no el cliente, diga cuánto falta de cupo.
- **Resultado.** ADR-028 en `docs/architecture-decisions.md`. Contrato cambiado en `docs/api/openapi.yaml` (POST, `InvoiceSelectionRequest`, `shortfall` en `CreditImpact` y `CreditProjection`, `availableAfter` con piso en 0), `docs/api/errors.md` y `docs/api/README.md`. Decisiones tomadas por el agente: eliminar el GET (sin clientes externos), `availableAfter` en `0.00` con `shortfall`, `shortfall` por proyección y el mayor en el nivel superior.
- **Verificación.** `openapi.yaml` parseado con PyYAML y referencias `$ref` comprobadas. Markdown revisado a mano. No se compiló ni se probó backend ni frontend.

## Decisión del candidato

