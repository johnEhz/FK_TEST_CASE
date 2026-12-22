# FE-1: base Angular, ingreso, interceptor, facturas y cupo

- Herramienta y modelo: Kiro Crew (agente `kirocrew-worker` con el rol `pp-frontend-engineer`, Ruta C); modelo "Auto" elegido por el servidor.
- Prompt recibido (seed, anonimizado): "Rol pp-frontend-engineer, ítem FE-1, presupuesto 45m. Proyecto Angular 17+ en frontend/ (standalone, OnPush, strict); ingreso por rol con el login de desarrollo del contrato (RF-F1), token en memoria o sessionStorage; tipos del contrato en core/api/; HttpInterceptor con Authorization, Idempotency-Key solo en escrituras (conservada por intento lógico) y X-Correlation-Id; lista de facturas con selección solo de las elegibles y motivo tal como lo da el backend (RF-F2); cupo visible (RF-F6). El frontend no calcula dinero. Estados de carga, error y vacío; accesibilidad y 360 px. Pruebas del interceptor y de la guarda. Escribe solo frontend/** y docs/ai-usage/FE-1.md."
- Objetivo y contexto: base del frontend sobre los contratos aprobados en G2 (`docs/api/openapi.yaml`, `errors.md`, `README.md`) y SUP-10 (vista de cupo por rol).
- Resultado:
  - Proyecto Angular 21 (CLI instalada 21.2.8) en `frontend/`, componentes standalone con OnPush y señales, TypeScript strict.
  - `core/api/models.ts` con los tipos del contrato; montos como texto, sin conversión.
  - Interceptor funcional: `Authorization` (salvo ingreso), `X-Correlation-Id` por solicitud, `Idempotency-Key` solo en escrituras; con `IDEMPOTENCY_INTENT` la clave se conserva en `sessionStorage` por intento lógico. Un 401 con sesión cierra la sesión local.
  - Guardas `authGuard` (rol por `data.roles`) y `guestGuard`. Proveedor va a `/invoices`, operador a `/credit`.
  - Facturas: solo las elegibles se seleccionan (máximo 50); las demás muestran `ineligibleReasons[].message` del backend. Panel de cupo con la forma `SUPPLIER` u `OPERATOR`.
- Verificación hecha por el agente: `npx ng build` en verde y `npx ng test --watch=false` con 15 pruebas en verde (Vitest con jsdom). No se probó contra el backend real ni en un navegador.
- Decisión del candidato:
