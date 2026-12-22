# P3-QA - Plan de pruebas con trazabilidad y colección .http ES-01..ES-12

- Fecha y hora: 2026-12-21, de las 20:19 a las 20:50 aproximadamente (America/Bogota, reloj del equipo; estimación, no medición).
- Herramienta y modelo: Kiro Crew / `pp-qa-security` (Ruta C, sesión `kirocrew-worker`) / modelo "Auto" (selección dinámica del servidor; no se conoce el modelo exacto).
- Prompt recibido (seed, anonimizado):
  > Rol: pp-qa-security (Ruta C). Ítem P3-QA. Lee el prompt de QA, las políticas de Git y de orquestación, arquitectura, reglas de negocio, la skill quality-security, el plan de ejecución, el enunciado (ES-01..ES-12, Anexos A y B), requisitos, criterios, supuestos, los contratos aprobados en G2 y tu revisión previa. Trabaja en un worktree propio, rama `test/p3-qa` desde `release`. Haz `docs/test-plan.md` con matriz de trazabilidad completa (RN, RF, RF-F, ES a caso, tipo de prueba e ítem que la hace verde), un caso por ES con datos del Anexo A, reloj fijo y modo de tesorería; `docs/requests/*.http` contra las rutas exactas de `openapi.yaml`, con variables para token y `Idempotency-Key`, sin secretos; y este archivo. No toques `backend/`. Valida que cada ruta `.http` exista en `openapi.yaml`. Push de la rama.
- Objetivo y contexto: dejar el plan y la colección listos antes de que existan el backend y el frontend, para que QA-ACC escriba las pruebas de aceptación sobre casos ya numerados.
- Archivos leídos: enunciado completo; `docs/api/openapi.yaml` (rutas, descripciones y los esquemas de solicitud, `Negotiation`, `NegotiationPage`, `TreasuryPaymentList`); `docs/api/README.md` secciones 4 a 6; lista de códigos de `docs/api/errors.md`; líneas de ES de `docs/requirements.md`; criterios AC-001..AC-124 de `docs/acceptance-criteria.md` (texto completo solo de AC-013 y AC-101..AC-112); recomendaciones de prueba de `docs/reviews/architecture-review.md`; ítems BE/FE/QA de `execution-plan.md`.
- Archivos que NO leí completos: el prompt `qa-security.md`, los steering (se aplicaron los cargados en la sesión), la skill `quality-security`, `docs/assumptions.md`, `ARCHITECTURE.md` y `docs/architecture-decisions.md`. Las referencias a SUP y ADR salen de lo citado en `openapi.yaml`, `README.md` de la API y los criterios.
- Resultado: `docs/test-plan.md` (estrategia, 4 matrices RN, RF, RF-F y ES, 12 casos de escenario y un catálogo de 132 casos TC-*), `docs/requests/` con 4 archivos `.http` (132 solicitudes), `parallel.ps1` (ES-03 y ES-05 en paralelo), `check-routes.ps1` (verificador) y este archivo. Commits en la rama `test/p3-qa` (ver `git log`).
- Verificación hecha por el agente:
  - `powershell -ExecutionPolicy Bypass -File docs/requests/check-routes.ps1`: 19 operaciones en `openapi.yaml`, 132 solicitudes `.http`, 0 no encontradas, 0 operaciones sin solicitud.
  - `parallel.ps1`: solo análisis de sintaxis con el parser de PowerShell (0 errores). **No se ejecutó**: no hay API y PowerShell 7 (`pwsh`) no está instalado en el equipo.
  - Los `.http` **no se ejecutaron** (no existe la API). Los campos usados de las respuestas (`id`, `accessToken`, `items`, `totalItems`) salen de `openapi.yaml`.
  - Verificación manual de cifras: ES-01 (descuento 131,25 + 18,75 + 0,50 = 150,50; comisión 50,00 + 12,50 + 2,00 = 64,50; neto 12.485,50), INV-010 (107,1875 a 107,19) y plazo de INV-010 (49 días).
  - Todos los ES-01..ES-12 y RN-01..RN-20, RF-01..RF-11, RF-X1, RF-F1..RF-F6 aparecen en el plan (búsqueda por texto).
  - No se revisó la ortografía ni se renderizó el Markdown.
- Dudas o errores detectados en el propio trabajo:
  - Cada escenario de los `.http` pide "preparación" (reset, ingreso, reloj, tesorería) y el archivo solo la incluye completa al inicio de cada archivo; los escenarios siguientes la repiten por referencia, no por bloques.
  - ES-09 antes del pago y la cancelación válida de una `CONFIRMED` dependen de `Worker:InitialDelaySeconds`, que viene del `README` de la API y no se comprobó.
  - Una versión inicial del plan puso el festivo del 9 de marzo con redacción confusa en TC-CAL-07; se corrigió.
  - La forma de la respuesta de `GET /credit` no se leyó completa; el script `parallel.ps1` busca un número negativo en el texto de la respuesta, lo que es una comprobación gruesa.
- Decisión del candidato: (vacío; la escribe el candidato al consolidar en `AI_USAGE.md`).
- Cómo lo verificó el candidato: (vacío).
