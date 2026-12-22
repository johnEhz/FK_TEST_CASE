# Resultados de pruebas (VAL-1)

Rama `test/val-1` sobre `release` @e6b4477 más una **fusión local** (`--no-ff`, solo para probar) de `feature/frontend-fix-fe-2` @7bf410b. Código evaluado: commit `f7c1d06` (los commits siguientes de la rama solo añaden documentos y el script `docs/requests/run-es.ps1`).
Entorno: Windows, .NET SDK 8, Docker 29.1.2 con PostgreSQL 16, API en contenedor (Development, `Dev:EnableHooks=true`, reloj `Frozen` 2026-03-02T10:00:00-05:00, worker activo).

## 1. Suites

| Suite | Comando | Resultado | Commit |
|---|---|---|---|
| Compilación backend | `dotnet build backend/ProntoPago.sln` | 0 advertencias, 0 errores | f7c1d06 |
| Unitarias | `dotnet test backend/tests/ProntoPago.UnitTests --no-build` | 79 superadas, 0 fallidas, 0 omitidas | f7c1d06 |
| Integración | `dotnet test backend/tests/ProntoPago.IntegrationTests --no-build` | 110 superadas, 0 fallidas, 0 omitidas | f7c1d06 |
| Aceptación | `dotnet test backend/tests/ProntoPago.AcceptanceTests --no-build` | 63 superadas, 0 fallidas, **2 omitidas**, total 65 | f7c1d06 |
| Frontend build | `npx ng build` (desde `frontend/`) | Correcto; `index.html` sin `onload` | f7c1d06 |
| Frontend pruebas | `npx ng test --watch=false` | 16 archivos, 58 superadas, 0 fallidas | f7c1d06 |
| Vulnerabilidades | `npm audit --omit=dev`; `dotnet list package --vulnerable` | 0 / ninguna | f7c1d06 |

Las 2 omitidas están en `Be4ScenarioTests.cs:259` (ES-07 consulta sin respuesta) y `:266` (reinicio a mitad de desembolso). Ambas declaran su cobertura en integración: `DisbursementRecoveryTests.UnknownResult_QueryWithoutAnswer_NeverPaysBlindAndLaterRetryResolvesToDisbursed` y `DisbursementRecoveryTests.Restart_AfterPayingBeforeRecording_ResumesQueriesFirstAndDoesNotPayAgain`, que están entre las 110 verdes.

## 2. Docker

| Paso | Comando | Resultado |
|---|---|---|
| Imágenes | `docker compose build` | api y web construidas |
| Arranque | `docker compose up -d db api web` | db healthy, api y web arriba |
| Semilla | `docker compose run --rm seed` | "Base migrada y semilla del Anexo A cargada" |
| Salud | `GET :5080/health` | `{"status":"Healthy"}` |
| Web con estilos (M-02) | `GET :4200/` y `GET :4200/styles-5X7YNRWU.css` | 200; CSS `text/css` 3075 bytes; HTML sin `onload` ni `<style>`; CSP con `script-src 'self'` |
| Cierre | `docker compose down` | Contenedores abajo; volumen `prontopago_prontopago-pgdata` conservado |

Nota de entorno: el volumen conservaba la contraseña de una corrida anterior y la semilla falló con `28P01`. Se sincronizó con `ALTER USER` dentro del contenedor, sin borrar el volumen (ver hallazgo I-01).

## 3. ES-01..ES-12 contra la API en Docker

Comando: `powershell -NoProfile -ExecutionPolicy Bypass -File docs/requests/run-es.ps1 -Rounds 5` con `PRONTOPAGO_SEED_PASSWORD` del `.env` local. Resultado global: **75/75 comprobaciones correctas, 0 fallas**. El script usa las mismas rutas, cuerpos y esperados de `docs/requests/es-*.http` (Windows PowerShell 5.1 no ejecuta `parallel.ps1`, que pide PowerShell 7). `check-routes.ps1` sigue valiendo para las rutas.

| ES | Qué se comprobó | Resultado |
|---|---|---|
| ES-01 | Anexo B: INV-001 neto 9818.75, INV-002 2469.25, INV-004 197.50; total 12700.50 / neto 12485.50; confirmar 200 CONFIRMED y luego DISBURSED; un pago; cupo utilizado 12700.50, reservado 0.00 | OK |
| ES-02 | 422 `INVOICES_NOT_ELIGIBLE` con TERM_TOO_SHORT, NOT_FOUND, INVOICE_NOT_AVAILABLE; cupo 0.00 / 0.00 | OK |
| ES-03 | Misma clave dos veces: misma respuesta. 20 en paralelo, 5 rondas: 20x200 cada vez, una negociación, un pago | OK |
| ES-04 | Misma clave otro contenido: 422 `IDEMPOTENCY_KEY_REUSED`, B sigue QUOTED. Sin clave: 400 `IDEMPOTENCY_KEY_REQUIRED` | OK |
| ES-05 | 2 proveedores a la vez, 5 rondas: siempre una 200 y una 409 `INSUFFICIENT_CREDIT`; reservado 30000.00, disponible 20000.00. 20 confirmaciones paralelas del mismo id: 1x200, 19x409; a lo sumo un pago | OK |
| ES-06 | TRANSIENT_ERROR x2: DISBURSED, un pago | OK |
| ES-07 | TIMEOUT_AFTER_SUCCESS: DISBURSED, un pago, línea de tiempo con `AMBIGUITY_DETECTED` y `AMBIGUITY_RESOLVED:PAID` | OK |
| ES-08 | PERMANENT_REJECTION: DISBURSEMENT_FAILED con cupo reservado 10000.00; operador cierra: CLOSED, cupo 0.00, sin pago; retry sobre CLOSED 409 `TRANSITION_NOT_ALLOWED` | OK |
| ES-09 | Republicar el mensaje dos veces (202/202): sigue DISBURSED, un pago | OK |
| ES-10 | cancel/retry/close sobre DISBURSED: 409 `TRANSITION_NOT_ALLOWED` x3; estado y cupo iguales; cancelar QUOTED 409 | OK |
| ES-11 | Negociación ajena = inexistente (404 `NOT_FOUND`, mismo mensaje); cancel y confirm ajenos 404; listas e inventario aislados; factura ajena = inexistente al simular; sin token 401; token basura 401; JWT vencido 401 `UNAUTHENTICATED` | OK |
| ES-12 | Reloj a 10:16: confirmar 409 `QUOTE_EXPIRED`, sin pago, cupo 0.00 | OK |

## 4. Reinicio a mitad de desembolso

Con TIMEOUT_AFTER_SUCCESS: confirmar y ejecutar `docker kill prontopago-api-1`, luego `docker compose start api`. Cuatro rondas: las cuatro terminan DISBURSED con **un** pago. Línea de tiempo: `PAYMENT_ATTEMPT:TIMEOUT > AMBIGUITY_DETECTED > AMBIGUITY_RESOLVED:PAID > DISBURSED`. Limitación: el corte llega en una carrera de tiempos y no se puede asegurar que cayera entre el pago y el registro. Ese punto exacto lo cubre la prueba de integración `Restart_AfterPayingBeforeRecording_...` (verde).

## 5. Seguridad (resumen; detalle en `docs/security-review.md`)

JWT con firma alterada, payload con rol cambiado, `alg:none` (con y sin rol OPERATOR) y firma de otra clave: 401 en todos. Roles: OPERATOR no simula (403), SUPPLIER no cierra (403) ni entra a `/dev`. Campos extra (`amount`, `rate`, `status`, `role`, `supplierId`): 400 `VALIDATION_ERROR`. Historial git sin secretos.

## 6. Defectos

Ninguno crítico, alto ni medio. Ver hallazgos bajos e informativos en `docs/security-review.md`.


## 9. Actualización API-ENV-QA (sobre ADR-020)

Rama `test/api-env-qa` sobre `release` @64e86b5 más la fusión local de `docs/api-env-arch` @07308cf, `feature/backend-api-env` @198d140, `feature/frontend-api-env` @b0b93f3 y `docs/ops-up` @278a331. Código evaluado: commit `79fcf44` (más el ajuste de `run-es.ps1` del commit siguiente). Detalle y hallazgos: `docs/reviews/api-env-qa.md`.

| Suite | Comando | Resultado |
|---|---|---|
| Unitarias | `dotnet test backend/tests/ProntoPago.UnitTests -m:1` | 79 superadas, 0 fallidas |
| Integración | `dotnet test backend/tests/ProntoPago.IntegrationTests -m:1` | 117 superadas, 0 fallidas |
| Aceptación | `dotnet test backend/tests/ProntoPago.AcceptanceTests -m:1` | 63 superadas, 0 fallidas, 2 omitidas (las mismas de la sección 1), total 65 |
| Frontend | `npx ng test --watch=false` (desde `frontend/`) | 26 archivos, 88 superadas, 0 fallidas |
| Docker | `scripts/up.ps1 -Seed`, `docs/requests/run-es.ps1`, `scripts/up.ps1 -Down` | login de los 3 usuarios con `data.accessToken`; run-es 67/67 comprobaciones, 0 fallas; volumen conservado |

Antes del ajuste, 55 de 65 pruebas de aceptación fallaban por el formato. El ajuste solo cambió dónde se leen los datos (`data` y `meta`); ninguna aserción se debilitó. Dos pruebas que comparaban el cuerpo crudo de dos GET distintos ahora comparan `data`, porque `meta.correlationId` cambia en cada solicitud. Las repeticiones idempotentes (RN-18) siguen comparando el cuerpo crudo completo, byte a byte.

No ejecutado: `docs/requests/parallel.ps1` (pide PowerShell 7; `run-es.ps1` cubre ES-03 y ES-05 en paralelo), `ng build`, `dotnet build` de la solución completa, los `.http` (necesitan un cliente REST).

## 10. Actualización VAL-2 (antes de promover `release` a `main`)

Rama `test/val-2` sobre `feature/frontend-fix-n` @52aa435 (base `release` @20c1ab5). Detalle y hallazgos: `docs/reviews/val-2.md`.

| Suite | Comando | Resultado |
|---|---|---|
| Compilación | `dotnet build backend/ProntoPago.sln` | 0 advertencias, 0 errores |
| Unitarias | `dotnet test backend/tests/ProntoPago.UnitTests --no-build` | 91 superadas, 0 fallidas |
| Integración | `dotnet test backend/tests/ProntoPago.IntegrationTests --no-build` | 161 superadas, 0 fallidas |
| Aceptación | `dotnet test backend/tests/ProntoPago.AcceptanceTests --no-build` | 83 superadas, 0 fallidas, 2 omitidas (total 85) |
| Frontend | `npx ng build`; `npx ng test --watch=false` | build correcto; 41 archivos, 156 superadas, 0 fallidas |
| Docker | proyecto `prontopago-val2`, `CLOCK_MODE=Frozen`, `docs/requests/run-es.ps1` | 67/67 comprobaciones OK, 0 fallas; `down -v` hecho, 0 contenedores propios ni de Testcontainers |
| Tooltip (Chrome headless) | `docs/reviews/val-2/walk.mjs` a 1280 y 360 px | 4 de 4 abren hacia arriba a 1280 px sin tapar encabezado, "Por página" ni el texto "Vence"; N-04 y N-05 bajos |

Defectos: ninguno crítico, alto ni medio. Bajos: N-04 (primera fila tapa parte de la línea "Fecha valor" a 1280 px) y N-05 (a menos de 600 px el panel tapa el vencimiento de su fila). No ejecutado: `parallel.ps1` (PowerShell 7) y los `.http` (cliente REST).
