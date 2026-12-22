# AI usage: API-ENV-FE

- **Herramienta y modelo:** Kiro Crew, agente pp-frontend-engineer (modelo seleccionado dinámicamente, "Auto").
- **Prompt recibido (anonimizado):** implementar en el frontend ADR-020 (sobre `{ data, meta }` y paginación estándar) contra `docs/api/openapi.yaml` de `origin/docs/api-env-arch`; tipos en `core/api/` uno por archivo; servicios leen `data`/`meta`; errores sin envolver; sin cálculo de dinero; actualizar specs; sin cambiar `docs/api`.
- **Objetivo y contexto:** el backend envuelve toda respuesta de éxito; el cliente debe leer `body.data` y `body.meta`.
- **Resultado:** tipos `ApiResponse<T>`, `PagedResponse<T>`, `ResponseMeta`, `PageMeta`, `InvoiceListMeta` (generados con `ng g interface`); `core/api/api-envelope.ts` con `unwrap`, `toInvoiceList` y `toNegotiationPage`; los cuatro servicios los usan. Los componentes no cambian: `InvoiceList` y `NegotiationPage` quedan como modelos de vista que arman los servicios. Specs actualizados con respuestas envueltas y un spec nuevo (`api-envelope.spec.ts`).
- **Verificación:** `npx ng build` sin errores; `npx ng test --watch=false`: 26 archivos, 88 pruebas en verde.
- **Decisión del candidato:**