# AI_USAGE: borrador del ítem BE-1

- **Ítem:** BE-1, solución .NET 8 en capas, configuración y reloj, base de datos, semilla, JWT, errores e idempotencia.
- **Herramienta y modelo:** Kiro Crew, agente `kirocrew-worker` con el rol `pp-backend-engineer`. Modelo: selección automática del servidor (no se conoce el nombre exacto).
- **Rama:** `feature/backend-be-1`.

## Prompt recibido (seed, anonimizado)

Despachado por la sesión Conductor: leer rol, steering, skills, plan y contratos G2. Crear la solución y las capas (máximo 4 proyectos de producción), `global.json` para SDK 8 (ADR-016), configuración y reloj fijable, base de datos del ADR con migraciones y semilla del Anexo A por comando, `/health`, login de desarrollo y JWT con roles, formato de error estable con `correlationId`, middleware de idempotencia RN-18, `JsonUnmappedMemberHandling.Disallow`, CORS por configuración y el esqueleto de `ProntoPago.AcceptanceTests`. Pruebas unitarias e integración de lo construido. Escribir solo en `backend/**` y `docs/ai-usage/BE-1.md`.

## Objetivo y contexto

Dejar la base técnica que usan BE-2 (dominio y negociaciones) y BE-3 (trabajador y tesorería) sin tocar `docs/api/`.

## Resultado

- Proyectos `Domain`, `Application`, `Infrastructure`, `Api` y pruebas `UnitTests`, `IntegrationTests`, `AcceptanceTests` (vacío) en `backend/ProntoPago.sln`.
- `backend/global.json` (SDK 8.0.x, `latestFeature`).
- SQLite con EF Core. Migración inicial escrita en SQL con CHECK, triggers de inmutabilidad de `audit_log` y tabla de idempotencia. PRAGMA `busy_timeout`, `foreign_keys` y `journal_mode=WAL` en cada conexión.
- Semilla del Anexo A: `dotnet run --project backend/src/ProntoPago.Api -- seed` (requiere `PRONTOPAGO_SEED_PASSWORD`).
- Reloj de negocio `IClock` (System, Frozen, Running) sobre `TimeProvider`, zona UTC-5.
- JWT HS256 (clave de `PRONTOPAGO_JWT_SIGNING_KEY`, mínimo 32 bytes), login con PBKDF2, 401, 403 y 404 en formato estable.
- Middleware de correlación, manejador global de errores e idempotencia (ADR-006).
- CORS por `Cors:AllowedOrigins`, OpenAPI en `/openapi/v1.json` y `/docs`.

## Verificación hecha por el agente

- `dotnet build backend/ProntoPago.sln` sin advertencias ni errores.
- `dotnet test backend/ProntoPago.sln` en verde (ver el informe final del ítem para los totales y el commit).
- Semilla ejecutada dos veces contra una base temporal: la segunda no cambia nada.
- Revisión del diff en busca de secretos antes de cada commit.

## Decisión del candidato

(Lo escribe el candidato al consolidar en `AI_USAGE.md`.)
