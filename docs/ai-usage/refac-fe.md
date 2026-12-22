# AI usage: REFAC-FE

- **Herramienta y modelo:** Kiro Crew, agente `pp-frontend-engineer` (modelo elegido por el servidor, "Auto").
- **Prompt recibido (anonimizado):** corregir los templates del frontend. Sacar tablas, filtro y formulario de login de las páginas a componentes de presentación (`ng g c`, `input()`/`output()`, OnPush, sin HttpClient). Pasar login a `@if`/`@for`. Mover ternarios de texto a `computed()` o pipes. Sin cambios de comportamiento, rutas ni contrato. `ng build` y `ng test` en verde, con specs de lo nuevo.
- **Contexto:** release @d033758. `login.html` ya usaba `@if`/`@for`; solo faltaba extraer el formulario.
- **Resultado:** componentes `invoice-table`, `login-form`, `negotiations-filter`, `negotiations-table`, `negotiation-summary`, `negotiation-actions`, `quote-header`, `quote-actions`; pipe `amountOrText`; `negotiationStatus` acepta texto por defecto; `computed()` para títulos y etiquetas de botones.
- **Verificación:** `ng test --watch=false` 25 archivos, 85 pruebas en verde; `ng build` sin errores. Los specs de páginas existentes pasan sin cambios.
- **Su decisión:** (la escribe el candidato).
