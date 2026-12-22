# Uso de IA: API-ENV-ARCH

- **Herramienta y modelo:** Kiro Crew, agente `kirocrew-worker` con el rol pp-solution-architect. Modelo: selección automática del servidor (no informado).
- **Prompt recibido (anonimizado):** Diseñar ADR-020 y ajustar `docs/api/` para que toda respuesta de éxito use el sobre `{ data, meta }`, con paginación estándar; errores sin envolver; 204 sin cuerpo; regla de controladores delgados; la idempotencia guarda el sobre completo.
- **Objetivo y contexto:** el usuario pidió respuestas y paginación estándar. Cambia el contrato aprobado en G2; su pedido es la aprobación.
- **Resultado:** ADR-020; `openapi.yaml` con `ResponseMeta`, `PageMeta`, `InvoiceListMeta` y 12 esquemas `*Envelope`; README y errors.md ajustados.
- **Decisiones que tomó la IA y el candidato debe revisar:** `/health` va dentro del sobre; `/openapi/v1.json` y `/docs` quedan fuera; `valueDate` de facturas pasa a `meta.valueDate`; en una repetición idempotente `meta.correlationId` es el original.
- **Verificación:** `openapi-spec-validator` OK, 19 rutas, sin referencias rotas ni esquemas sin uso; `validate-orchestration.ps1` 185 comprobaciones, 0 errores.
- **No verificado:** la implementación (backend y frontend) y la prueba de forma contra el contrato.
- **Decisión del candidato:**