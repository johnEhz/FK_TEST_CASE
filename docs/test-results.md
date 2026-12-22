# Resultados de pruebas INT-1

- Fecha: 2026-12-21 (hora de Bogota). Autor: pp-qa-security.
- Base: `origin/release` @ `dca4743` + fusion local `--no-ff` de `origin/feature/backend-fix-be-1` @ `b84ca88` (solo para esta prueba; no esta en `release`).
- Commit de partida de las pruebas: `b1727ff` (rama `test/int-1`; el commit final con las pruebas reactivadas se indica en el informe del item).

## 1. Pruebas de aceptacion ES-01..ES-12

Comando exacto (desde la raiz del repositorio, con Docker en marcha para Testcontainers):

```
dotnet test backend/tests/ProntoPago.AcceptanceTests --nologo
```

Resultado: **Superadas 63, fallidas 0, omitidas 2, total 65** (24 s).

Cambios hechos en `backend/tests/ProntoPago.AcceptanceTests`:

- Se quitaron los `Skip` de BE-2, BE-3 y BE-4 (63 pruebas activas).
- `AcceptanceApp` pasa de SQLite a PostgreSQL 16 con Testcontainers (ADR-019), igual que `IntegrationTests`: se agrego `PostgresServer.cs` y el paquete `Testcontainers.PostgreSql`. `is_active = 0/1` pasa a `false/true`; la prueba de auditoria inmutable espera `PostgresException`.
- `Es07_TimeoutAfterSuccess...`: ya no exige un evento `TREASURY_QUERY` entre la ambiguedad y su resolucion. La implementacion registra la consulta que confirma el pago dentro de `AMBIGUITY_RESOLVED` (outcome `PAID`); `TREASURY_QUERY` solo aparece si tesoreria no responde (`DisbursementProcessor.cs:117,126,190`). El contrato solo lista el tipo. La prueba ahora exige detectada < resuelta y outcome `PAID`.
- `Es12_QuoteAt2359...`: vuelve a ingresar tras mover el reloj. El JWT dura 60 min segun el reloj de negocio, y al pasar de las 10:00 a las 23:59 el token expira (401). Era un defecto de la prueba, no del backend.
- Siguen omitidas, con motivo: `Es07_TreasuryDoesNotAnswerTheStatusQuery...` y `Restart_InTheMiddleOfDisbursement...`. Las cubren `IntegrationTests.DisbursementRecoveryTests` (`UnknownResult_QueryWithoutAnswer_...` y `Restart_AfterPayingBeforeRecording_...`) porque necesitan un doble de `ITreasuryGateway` en proceso y reiniciar el host. No se ejecutaron en esta corrida.

## 2. Docker de punta a punta

Proyecto de compose `prontopago-int` (volumen propio `prontopago-int_prontopago-pgdata`). El volumen anterior `prontopago_prontopago-pgdata` ya existia con otra contrasena y no se toco.

| Paso | Comando | Resultado |
|---|---|---|
| Memoria | `Win32_OperatingSystem.FreePhysicalMemory` | 5,3 GB libres antes de arrancar Docker Desktop. Bajo a 1,4 GB tras construir `web` (`vmmemWSL` 3,6 GB). |
| Build | `docker compose build api` y luego `build web` | Ambas correctas. |
| Arranque | `docker compose -p prontopago-int up -d db api web` | `db` healthy, `api` y `web` arriba. |
| Semilla | `docker compose run --rm seed` | "Base migrada y semilla del Anexo A cargada". |
| Salud | `GET /health` | 200 `{"status":"Healthy"}` con `X-Correlation-Id`. |
| Login | `POST /api/v1/auth/login` | `proveedor1` y `proveedor2` (SUPPLIER) y `operador` (OPERATOR): 200. |
| Flujo | simular INV-001 + INV-002, confirmar, esperar | `QUOTED` -> `CONFIRMED` -> `DISBURSED`. Descuento 131,25 y 18,75; comision 50,00 y 12,50; neto 9.818,75 y 2.469,25 (vectores del Anexo B). Neto total 12.288,00. Un solo pago en tesoreria (`PAY-be7f185a...`). `GET /credit`: usado 12.500,50, disponible del pagador 37.499,50. |

Para este flujo el `.env` local uso `ASPNETCORE_ENVIRONMENT=Development`, `CLOCK_MODE=Frozen` y `DEV_ENABLE_HOOKS=true` (con el reloj real las facturas del Anexo A ya estarian vencidas). El `.env` esta ignorado por git (`git check-ignore .env` lo confirma) y no se agrego.

Al final: `docker compose down` (el volumen se conserva).

## 3. M-02 (CSP de nginx)

Resultado: **confirmado, con efecto real.**

- `curl -i http://localhost:4200/`: la CSP es `default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; ...`. Los estilos en linea estan permitidos (`style-src` con `'unsafe-inline'`).
- Pero `index.html` trae `<link rel="stylesheet" href="styles-5X7YNRWU.css" media="print" onload="this.media='all'">` (carga diferida de Beasties). Un manejador `onload` en linea cuenta como script y `script-src 'self'` lo bloquea.
- Edge sin interfaz (`--dump-dom`, JS ejecutado, `<app-root>` renderizado): el enlace sigue con `media="print"`. La hoja principal nunca se aplica; solo queda el CSS critico en linea.
- Dueno: frontend. Opciones: desactivar la carga diferida (`optimization.styles.inlineCritical: false` en `frontend/angular.json`) o dejar de usar `onload`. No conviene agregar `'unsafe-inline'` a `script-src`.

## 4. Hallazgos

| Id | Severidad | Hallazgo | Archivo | Dueno |
|---|---|---|---|---|
| H-01 | Media | M-02: la CSP bloquea el `onload` que activa la hoja de estilos; la UI queda sin la hoja principal. | `frontend/angular.json` (optimizacion de estilos) y `frontend/nginx-security-headers.conf:7` | frontend |
| H-02 | Baja | `docker-compose.yml` falla con otra contrasena si ya existe el volumen `prontopago_prontopago-pgdata`: `password authentication failed` (28P01) y la semilla no corre. Falta documentarlo en el README (usar `down -v` o otro nombre de proyecto). | `docker-compose.yml` / README | infraestructura y documentacion |
| H-03 | Baja | Contrato y codigo difieren en `TREASURY_QUERY`: el contrato lo lista como tipo de evento, pero la consulta que confirma el pago solo deja `AMBIGUITY_RESOLVED`. Aclarar en `openapi.yaml` cuando se emite. | `docs/api/openapi.yaml:1163`, `DisbursementProcessor.cs:117,126,190` | arquitecto (contrato) |
| H-04 | Info | B-06 de REV-BE-4 sigue abierto: `reason` en el error de `close`. | `docs/api/openapi.yaml`, `errors.md` | arquitecto (contrato) |

## 5. No ejecutado

- `dotnet test` de `ProntoPago.UnitTests` e `ProntoPago.IntegrationTests` (incluidas las pruebas nuevas de FIX-BE-1). Se omitio por memoria (1,4 a 1,9 GB libres tras los builds).
- `ng test` del frontend, la pantalla de operador en el navegador y la CSP con otros origenes de API.
- Un navegador con consola real: M-02 se comprobo con Edge sin interfaz y el DOM resultante, no con la consola.

