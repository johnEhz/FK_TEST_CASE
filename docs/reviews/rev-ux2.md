# REV-UX2: revisión de FIX-UX-FE (50c63e7)

Rama `test/rev-ux2` = `test/rev-ux` (74da8e9) + `feature/frontend-fix-ux` (50c63e7) + `release` (d12efcb). Revisión estática del diff contra `feature/frontend-ux`; no se corrieron pruebas (regla vigente de QA).

## Veredicto

**Aprobada para fusionar.** 0 altos, 0 medios, 2 bajos.

## DEF-UX-01 (clave de idempotencia): resuelto

`isDefinitiveRejection` (`core/api/api-error.ts`) devuelve `true` solo para `HttpErrorResponse` con estado 400 a 499, salvo 429 y salvo el código `REQUEST_IN_PROGRESS`.

| Caso | Resultado por código |
|---|---|
| 4xx de negocio (409 cupo, 409 cotización vencida, 422, 404) | Clave nueva (`keys.clear`) |
| Red (estado 0), timeout, 5xx | Misma clave |
| 429 y 409 `REQUEST_IN_PROGRESS` | Misma clave |

- Confirmar: `quote-page.ts:109`. Cancelar, reintentar y cerrar del operador: `negotiation-detail-page.ts:134` (las tres acciones pasan por `run()`).
- Pruebas nuevas: `api-error.spec.ts` (casos 4xx, red, 5xx, 429, en proceso) y dos casos en `quote-page.spec.ts` (clave nueva tras 409, misma clave tras 503). No se ejecutaron.

## DEF-UX-02 (tabla de impacto bajo 480 px): resuelto por código

- `styles.css`: bajo 480 px la tabla pasa a bloques apilados. Cada celda muestra su etiqueta con `data-label` (`::before`). El `thead` queda oculto solo visualmente (lectores de pantalla lo conservan).
- Las cifras llevan `white-space: nowrap`, así que no se parten.
- No se verificó a 360 px en pantalla (sin capturas por regla).

## Estructura y montos

- Sin incumplimientos: sin plantillas en línea, un tipo por archivo, la función nueva está en `core/api`.
- El diff no envía montos, tasas ni estados. Las cifras salen del backend.

## Hallazgos

| Id | Nivel | Detalle |
|---|---|---|
| N-01 | Bajo | `invoices-page.ts:175` (simular) borra la clave ante cualquier error salvo estado 0. Un 5xx, 429 o `REQUEST_IN_PROGRESS` genera clave nueva. Simular no reserva nada (RN-10), así que no hay riesgo de duplicado. Es incoherente con la regla nueva. Se sugiere usar `isDefinitiveRejection`. |
| N-02 | Bajo | Un 408 cuenta como rechazo definitivo (clave nueva). Si el backend o un proxy devuelve 408, el reintento usaría otra clave. El backend actual no lo emite. |

## Comandos (en `D:\Dev_Tools\FK_TEST_CASE-wt\qa`, commit del merge `e9eccd9`)

| Comando | Resultado |
|---|---|
| `dotnet build backend/ProntoPago.sln` | Correcto, 0 advertencias, 0 errores. Memoria libre 2,74 GB. |
| `ng build` (desde `frontend/`) | Correcto. Memoria libre 1,98 GB al iniciar, por debajo de 2,5 GB. |
| `docker compose build api web` | Imágenes `prontopago-api:local` y `prontopago-web:local` construidas. Memoria libre 2,81 GB. PowerShell marcó código 1 por el texto de progreso en stderr. Ambas dicen `Built`. |

## No verificado

`ng test`, `dotnet test`, vista a 360 px y CSP en contenedor. Riesgo: el apilado en pantalla real no está visto.
