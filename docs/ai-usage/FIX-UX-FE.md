# FIX-UX-FE

- **Herramienta y modelo:** Kiro Crew (pp-frontend-engineer), modelo Auto.
- **Prompt recibido (anonimizado):** Tarea FIX-UX-FE desde `feature/frontend-ux`: corregir DEF-UX-01 (clave de idempotencia reenviada tras un rechazo 4xx definitivo) y DEF-UX-02 (tabla de impacto en el cupo ilegible a 360 px). Sin cambiar contrato ni CSP.
- **Objetivo:** La clave se conserva solo en reintentos tras red, timeout o 5xx. Tras un 4xx de negocio el siguiente clic usa clave nueva. La tabla se lee completa a 360 px.
- **Resultado:**
  - `isDefinitiveRejection` en `core/api/api-error.ts` (4xx salvo 429 y 409 REQUEST_IN_PROGRESS). Lo usan la página de cotización (confirmar) y el detalle (cancelar, reintentar, cerrar). Antes el detalle borraba la clave también en 5xx.
  - Tabla de impacto: filas apiladas bajo 480 px con `data-label` y cifras con `white-space: nowrap`.
  - Pruebas nuevas: `api-error.spec.ts` y dos en `quote-page.spec.ts`.
  - No se hicieron los bajos L-01..L-03 (L-01 pide releer el detalle; no era trivial).
- **Verificación:** `ng build` OK. `ng test --watch=false` con `--include` de 3 specs: 17/17. Sin capturas, sin Docker, sin prueba visual a 360 px.
- **Decisión del candidato:**
